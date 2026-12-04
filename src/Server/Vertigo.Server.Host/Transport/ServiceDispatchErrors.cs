using System.Collections.ObjectModel;
using System.Data.Common;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Xml;
using CoreWCF;
using CoreWCF.Channels;
using CoreWCF.Description;
using CoreWCF.Dispatcher;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.Host.Logging;

namespace Vertigo.Server.Host.Transport;

internal sealed class ServiceDispatchErrors : IServiceBehavior, IErrorHandler, IDispatchMessageInspector
{
    internal const string FailureOwnerScope = "ServiceFailureOwner";
    private const string CorrelationProperty = "Vertigo.OperationCorrelation";
    private const int InitialRejectionLogLimit = 8;
    private const int RejectionLogInterval = 100;
    private static readonly EventId InvalidMessageEvent = new(2101, "InvalidServiceMessage");
    private static readonly EventId UnexpectedFailureEvent = new(2102, "UnexpectedServiceFailure");
    private static readonly EventId ForbiddenLobbyAccessEvent = new(2103, "ForbiddenLobbyAccess");
    private static readonly EventId MessageQuotaExceededEvent = new(2106, "MessageQuotaExceeded");
    private static readonly EventId ServicePersistenceFailedEvent = new(2107, "ServicePersistenceFailed");
    private static readonly EventId ServiceStorageFailedEvent = new(2108, "ServiceStorageFailed");
    private static readonly EventId ServiceCommunicationFailedEvent = new(2109, "ServiceCommunicationFailed");

    private readonly ILogger<ServiceDispatchErrors> _logger;
    private readonly Dictionary<string, (string Operation, string FaultAction)> _operations = new();
    private int _invalidMessageCount;
    private int _quotaRejectionCount;
    private int _databaseUnavailableCount;

    public ServiceDispatchErrors(ILogger<ServiceDispatchErrors> logger)
    {
        ArgumentNullException.ThrowIfNull(logger);
        _logger = logger;
    }

    public void ApplyDispatchBehavior(ServiceDescription description, ServiceHostBase host)
    {
        foreach (ServiceEndpoint endpoint in description.Endpoints)
        {
            foreach (OperationDescription operation in endpoint.Contract.Operations)
            {
                FaultDescription? fault = operation.Faults.FirstOrDefault(item =>
                    item.DetailType == typeof(ServiceFault));
                if (fault is not null && !operation.IsOneWay)
                {
                    _operations.TryAdd(operation.Messages[0].Action, (operation.Name, fault.Action));
                    if (!operation.OperationBehaviors.Contains(typeof(FailureScopeBehavior)))
                    {
                        operation.OperationBehaviors.Add(new FailureScopeBehavior(_logger));
                    }
                }
            }
        }

        ServiceDebugBehavior? debug = description.Behaviors.Find<ServiceDebugBehavior>();
        if (debug is not null)
        {
            debug.IncludeExceptionDetailInFaults = false;
        }

        foreach (ChannelDispatcher dispatcher in host.ChannelDispatchers.OfType<ChannelDispatcher>())
        {
            dispatcher.IncludeExceptionDetailInFaults = false;
            dispatcher.ErrorHandlers.Add(this);
            foreach (EndpointDispatcher endpoint in dispatcher.Endpoints)
            {
                endpoint.DispatchRuntime.MessageInspectors.Add(this);
            }
        }
    }

    public void AddBindingParameters(ServiceDescription description, ServiceHostBase host,
        Collection<ServiceEndpoint> endpoints, BindingParameterCollection parameters)
    {
    }

    public void Validate(ServiceDescription description, ServiceHostBase host)
    {
    }

    public bool HandleError(Exception error)
    {
        return false;
    }

    public void ProvideFault(Exception error, MessageVersion version, ref Message fault)
    {
        string? action = OperationContext.Current?.IncomingMessageHeaders?.Action;
        if (action is null || !_operations.TryGetValue(action, out (string Operation, string FaultAction) contract))
        {
            return;
        }

        using IDisposable? scope = BeginOperationScope(_logger, ownsFailure: false);
        if (error is FaultException<ServiceFault> { Detail: { } detail }
            && !string.IsNullOrWhiteSpace(detail.ErrorCode) && !string.IsNullOrWhiteSpace(detail.MessageKey))
        {
            LogSecurityRejection(contract.Operation, detail.ErrorCode);
        }
        else
        {
            fault = CreatePublicFault(error, version, contract);
        }
    }

    public object? AfterReceiveRequest(ref Message request, IClientChannel channel, InstanceContext instanceContext)
    {
        request.Properties[CorrelationProperty] = Guid.NewGuid();
        if (request.IsEmpty && request.Headers.Action is string action && _operations.ContainsKey(action))
        {
            throw new EmptyRequestBodyException();
        }

        return null;
    }

    public void BeforeSendReply(ref Message reply, object correlationState)
    {
    }

    private static IDisposable? BeginOperationScope(ILogger logger, bool ownsFailure)
    {
        MessageProperties? incoming = OperationContext.Current?.IncomingMessageProperties;
        Guid correlation = incoming is not null
            && incoming.TryGetValue(CorrelationProperty, out object? property) && property is Guid id
            ? id : Guid.NewGuid();
        Dictionary<string, object> scope = new() { [LoggingSettings.CorrelationProperty] = correlation };
        if (ownsFailure)
        {
            scope.Add(FailureOwnerScope, true);
        }

        return logger.BeginScope(scope);
    }

    private Message CreatePublicFault(Exception error, MessageVersion version,
        (string Operation, string FaultAction) contract)
    {
        ServiceFault detail = new();
        if (HasCause<QuotaExceededException>(error))
        {
            if (CanLogRejection(ref _quotaRejectionCount))
            {
                _logger.LogWarning(MessageQuotaExceededEvent, "A message quota was exceeded for {Operation}.",
                    contract.Operation);
            }
            detail.ErrorCode = ServiceErrorCodes.InvalidData;
            detail.MessageKey = ServiceMessageKeys.InvalidData;
        }
        else if (IsInvalidRequestBody(error))
        {
            if (CanLogRejection(ref _invalidMessageCount))
            {
                _logger.LogWarning(InvalidMessageEvent, "Could not deserialize request for {Operation}.",
                    contract.Operation);
            }
            detail.ErrorCode = ServiceErrorCodes.InvalidData;
            detail.MessageKey = ServiceMessageKeys.InvalidData;
        }
        else
        {
            DescribeOperationFailure(error, contract.Operation, detail);
        }

        FaultException<ServiceFault> response = new(detail, new FaultReason(detail.ErrorCode));
        return Message.CreateMessage(version, response.CreateMessageFault(), contract.FaultAction);
    }

    private void DescribeOperationFailure(Exception error, string operation, ServiceFault detail)
    {
        SqlException? sql = FindCause<SqlException>(error);
        SocketException? socket = FindCause<SocketException>(error);
        bool unavailable = sql is not null && IsDatabaseUnavailable(sql, socket);
        detail.ErrorCode = unavailable ? ServiceErrorCodes.DependencyUnavailable : ServiceErrorCodes.Unexpected;
        detail.MessageKey = unavailable ? ServiceMessageKeys.DependencyUnavailable : ServiceMessageKeys.Unexpected;
        if (!unavailable || CanLogRejection(ref _databaseUnavailableCount))
        {
            Exception cause = error.GetBaseException();
            EventId diagnostic = GetDiagnostic(error);
            LogLevel level = unavailable || diagnostic == ServiceCommunicationFailedEvent
                ? LogLevel.Warning : LogLevel.Error;
            _logger.Log(level, diagnostic,
                "Operation {Operation} failed with {ErrorType} ({HResult}). " +
                "SocketErrorCode: {SocketErrorCode}. SqlNumber: {SqlNumber}. " +
                "SqlClass: {SqlClass}. Category: {FailureCategory}.",
                operation, cause.GetType().FullName, cause.HResult, socket?.SocketErrorCode, sql?.Number,
                sql?.Class, unavailable ? nameof(ServiceErrorCodes.DependencyUnavailable) : diagnostic.Name);
        }
    }

    private static bool IsDatabaseUnavailable(SqlException sql, SocketException? socket)
    {
        return sql.IsTransient || socket is not null || sql.Number is -2 or 0 or 2 or 26 or 40 or 53 or 64 or 233;
    }

    private static bool CanLogRejection(ref int counter)
    {
        int count = Interlocked.Increment(ref counter);
        return count <= InitialRejectionLogLimit || count % RejectionLogInterval == 0;
    }

    private static EventId GetDiagnostic(Exception error)
    {
        EventId diagnostic = UnexpectedFailureEvent;
        if (HasCause<DbException>(error) || HasCause<DbUpdateException>(error))
        {
            diagnostic = ServicePersistenceFailedEvent;
        }
        else if (HasCause<CommunicationException>(error) || HasCause<SocketException>(error))
        {
            diagnostic = ServiceCommunicationFailedEvent;
        }
        else if (HasCause<IOException>(error) || HasCause<UnauthorizedAccessException>(error))
        {
            diagnostic = ServiceStorageFailedEvent;
        }

        return diagnostic;
    }

    private static bool IsInvalidRequestBody(Exception error)
    {
        return error is EmptyRequestBodyException
            || (error is NetDispatcherFaultException
                && (HasCause<XmlException>(error) || HasCause<FormatException>(error)
                    || HasCause<SerializationException>(error)))
            || (error is CommunicationException && HasCause<SerializationException>(error));
    }

    private static bool HasCause<T>(Exception error) where T : Exception
    {
        return FindCause<T>(error) is not null;
    }

    private static T? FindCause<T>(Exception error) where T : Exception
    {
        T? found = null;
        for (Exception? cause = error; cause is not null && found is null; cause = cause.InnerException)
        {
            found = cause as T;
        }

        return found;
    }

    private void LogSecurityRejection(string operation, string code)
    {
        if (code is ServiceErrorCodes.LobbyNotMember or ServiceErrorCodes.LobbyNotHost
            or ServiceErrorCodes.LobbyInviteNotAllowed)
        {
            Dictionary<string, object> properties = new() { ["EventCategory"] = "Security" };
            using IDisposable? scope = _logger.BeginScope(properties);
            _logger.LogWarning(ForbiddenLobbyAccessEvent, "Operation {Operation} was denied. Reason: {Reason}.",
                operation, code);
        }
    }

    private sealed class EmptyRequestBodyException() : Exception("The operation requires a SOAP body.");

    private sealed class FailureScopeBehavior : IOperationBehavior
    {
        private readonly ILogger _logger;

        public FailureScopeBehavior(ILogger logger)
        {
            _logger = logger;
        }

        public void ApplyDispatchBehavior(OperationDescription operation, DispatchOperation dispatch)
        {
            dispatch.Invoker = new ScopedInvoker(dispatch.Invoker, _logger);
        }

        public void AddBindingParameters(OperationDescription operation, BindingParameterCollection parameters)
        {
        }

        public void ApplyClientBehavior(OperationDescription operation, ClientOperation client)
        {
        }

        public void Validate(OperationDescription operation)
        {
        }
    }

    private sealed class ScopedInvoker : IOperationInvoker
    {
        private readonly IOperationInvoker _inner;
        private readonly ILogger _logger;

        public ScopedInvoker(IOperationInvoker inner, ILogger logger)
        {
            _inner = inner;
            _logger = logger;
        }

        public object[] AllocateInputs()
        {
            return _inner.AllocateInputs();
        }

        public async ValueTask<(object returnValue, object[] outputs)> InvokeAsync(object instance, object[] inputs)
        {
            using IDisposable? scope = BeginOperationScope(_logger, ownsFailure: true);
            return await _inner.InvokeAsync(instance, inputs);
        }
    }
}

using System;
using System.ServiceModel;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.Utilities.Localization.Services;

public sealed class ClientErrorText : IClientErrorText
{
    private readonly ITextLocalizer _localizer;

    public ClientErrorText(ITextLocalizer localizer)
    {
        _localizer = localizer;
    }

    public string FromResult<T>(ClientResult<T> result, string fallbackKey)
    {
        string key = result.Failure == FailureKind.Business && !string.IsNullOrWhiteSpace(result.MessageKey)
            ? result.MessageKey : GetTechnicalMessageKey(result.Failure, fallbackKey);
        return _localizer.Get(key);
    }

    public string FromException(Exception exception, string fallbackKey)
    {
        string key = exception is FaultException<ServiceFault> fault
            && !string.IsNullOrWhiteSpace(fault.Detail?.MessageKey)
            ? fault.Detail.MessageKey
            : GetTechnicalMessageKey(CommunicationFailureClassifier.Classify(exception), fallbackKey);
        return _localizer.Get(key);
    }

    public bool IsUnauthorized<T>(ClientResult<T> result)
    {
        return result.Failure == FailureKind.Business
            && result.ErrorCode == ServiceErrorCodes.Unauthorized;
    }

    public bool IsUnauthorized(Exception exception)
    {
        return exception is FaultException<ServiceFault> fault
            && fault.Detail?.ErrorCode == ServiceErrorCodes.Unauthorized;
    }

    private static string GetTechnicalMessageKey(FailureKind failure, string fallbackKey)
    {
        return failure switch
        {
            FailureKind.DependencyUnavailable => ServiceMessageKeys.DependencyUnavailable,
            FailureKind.Timeout => "Error.Timeout",
            FailureKind.MessageLimit => "Error.MessageLimit",
            FailureKind.ServerUnreachable => "Error.Connection",
            FailureKind.ProtocolFailure or FailureKind.SerializationFailure => "Error.ProtocolFailure",
            FailureKind.TransportFailure or FailureKind.ChannelClosed or FailureKind.ChannelFaulted
                => "Error.TransportFailure",
            _ => GetSecurityOrConfigurationMessageKey(failure) ?? fallbackKey
        };
    }

    private static string? GetSecurityOrConfigurationMessageKey(FailureKind failure)
    {
        return failure switch
        {
            FailureKind.SecurityFailure => "Error.SecureConnection",
            FailureKind.CertificateFailure => "Error.Certificate",
            FailureKind.ServerIdentityFailure => "Error.ServerIdentity",
            FailureKind.ConfigurationFailure => "Error.ConnectionConfiguration",
            _ => null
        };
    }
}

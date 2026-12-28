using System;
using System.ServiceModel;
using System.Threading.Tasks;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Utilities;

internal static class AuthenticatedOperation
{
    internal static Task<ClientResult<T>> RunAsync<T>(this PlayerSession session, long generation,
        Func<string, ClientResult<T>> operation)
    {
        return Task.Run(() => session.Run(generation, operation));
    }

    internal static ClientResult<T> Run<T>(this PlayerSession session, long generation,
        Func<string, ClientResult<T>> operation)
    {
        ClientResult<T> result;
        try
        {
            result = session.RunWithToken(generation, operation);
        }
        catch (OperationCanceledException)
        {
            result = ClientResult<T>.TechnicalFailure(FailureKind.ConfigurationFailure);
        }

        catch (FaultException<ServiceFault> ex) when (ex.Detail is { } fault
            && !string.IsNullOrWhiteSpace(fault.ErrorCode) && !string.IsNullOrWhiteSpace(fault.MessageKey))
        {
            result = fault.ErrorCode == ServiceErrorCodes.DependencyUnavailable
                ? ClientResult<T>.TechnicalFailure(FailureKind.DependencyUnavailable)
                : ClientResult<T>.BusinessFailure(fault.ErrorCode, fault.MessageKey);
        }
        catch (Exception ex)
        {
            FailureKind failure = CommunicationFailureClassifier.Classify(ex);
            if (failure == FailureKind.Unexpected)
            {
                Exception cause = ex.GetBaseException();
                ClientDiagnostics.Log.UnexpectedFailure(operation.Method.Name, cause.GetType().Name, cause.HResult);
            }

            result = ClientResult<T>.TechnicalFailure(failure);
        }

        return result;
    }
}

using System;
using System.Threading.Tasks;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Results;

namespace Vertigo.Client.UI.ViewModels.Utilities;

internal static class AuthenticatedRequest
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

        return result;
    }
}

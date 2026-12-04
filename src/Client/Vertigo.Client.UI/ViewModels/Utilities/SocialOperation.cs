using System;
using System.Threading.Tasks;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;

namespace Vertigo.Client.UI.ViewModels.Utilities;

public sealed class SocialOperation
{
    private readonly PlayerSession _session;
    private readonly ISessionGuard _guard;
    private readonly IClientErrorText _errors;

    public SocialOperation(PlayerSession session, ISessionGuard guard, IClientErrorText errors)
    {
        _session = session;
        _guard = guard;
        _errors = errors;
    }

    public long? GetRegisteredGeneration()
    {
        long? generation = _session.RegisteredGeneration;
        if (!generation.HasValue && !_session.IsAuthenticated)
        {
            _guard.Invalidate();
        }

        return generation;
    }

    internal ClientResult<T> Run<T>(long generation, Func<string, ClientResult<T>> operation)
    {
        return _session.Run(generation, operation);
    }

    public Task<ClientResult<T>> RunAsync<T>(long generation, Func<string, ClientResult<T>> operation)
    {
        return _session.RunAsync(generation, operation);
    }

    public bool IsCurrent(long original)
    {
        return _guard.IsCurrent(original);
    }

    public bool Check<T>(ClientResult<T> result, long original)
    {
        bool isCurrent = _guard.IsCurrent(original);
        if (isCurrent && _errors.IsUnauthorized(result))
        {
            _guard.Invalidate(original);
            isCurrent = false;
        }

        return isCurrent;
    }

    internal static void RecordUnexpected(Exception ex, string operation)
    {
        if (CommunicationFailureClassifier.Classify(ex) == FailureKind.Unexpected)
        {
            Exception cause = ex.GetBaseException();
            ClientDiagnostics.Log.UnexpectedFailure(operation, cause.GetType().Name, cause.HResult);
        }
    }

    public string Error<T>(ClientResult<T> result, string fallbackKey)
    {
        return _errors.FromResult(result, fallbackKey);
    }
}

using System.Diagnostics;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.Networking.Results;

[DebuggerDisplay("{ToString(),nq}")]
public sealed class ClientResult<TValue>
{

    public bool IsSuccess { get; private set; }

    public TValue? Value { get; private set; }

    public FailureKind Failure { get; private set; }

    public bool WasRequestSuppressed { get; private set; }

    public bool HasUnconfirmedOutcome => !IsSuccess && !WasRequestSuppressed
        && Failure is not (FailureKind.Business or FailureKind.ConfigurationFailure);

    public string ErrorCode { get; private set; } = string.Empty;

    public string MessageKey { get; private set; } = string.Empty;

    public bool IsConnectionFailure => CommunicationFailureClassifier.CanReconnect(Failure);
    private ClientResult()
    {
    }

    public static ClientResult<TValue> Success(TValue value)
    {
        return new ClientResult<TValue> { IsSuccess = true, Value = value, Failure = FailureKind.None };
    }

    public static ClientResult<TValue> BusinessFailure(string errorCode, string messageKey)
    {
        return new ClientResult<TValue>
        {
            Failure = FailureKind.Business,
            ErrorCode = errorCode,
            MessageKey = messageKey
        };
    }

    public static ClientResult<TValue> TechnicalFailure(FailureKind failure, bool wasRequestSuppressed = false)
    {
        return new ClientResult<TValue> { Failure = failure, WasRequestSuppressed = wasRequestSuppressed };
    }

    public override string ToString()
    {
        string text = IsSuccess ? "Success" : $"Failure {Failure}";

        if (Failure == FailureKind.Business)
        {
            text += $" {ErrorCode}";
        }

        return text;
    }
}

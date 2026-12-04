using System.Diagnostics.CodeAnalysis;
using System.ServiceModel;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Testing;

internal static class SmokeDiagnostic
{
    private static readonly HashSet<string> PublicCodes = ReadConstants(typeof(ServiceErrorCodes));
    private static readonly HashSet<string> PublicKeys = ReadConstants(typeof(ServiceMessageKeys));

    public static string Describe(string operation, Exception exception)
    {
        FailureKind kind = exception is FaultException<ServiceFault>
            ? FailureKind.Business : CommunicationFailureClassifier.Classify(exception);
        string description = $"{operation}: {kind} ({exception.GetType().Name}, 0x{exception.HResult:X8})";
        if (exception is FaultException<ServiceFault> { Detail: { } fault })
        {
            description += $" Code={KnownCode(fault.ErrorCode)} Key={KnownValue(PublicKeys, fault.MessageKey)}";
        }
        else if (exception is SmokeAssertionException assertion)
        {
            description += $" {assertion.Message}";
        }

        return description;
    }

    public static string KnownCode(string? code)
    {
        return KnownValue(PublicCodes, code);
    }

    public static void Require([DoesNotReturnIf(false)] bool condition, string message)
    {
        if (!condition)
        {
            throw Assertion(message);
        }
    }

    public static Exception Assertion(string message)
    {
        return new SmokeAssertionException(message);
    }

    private static string KnownValue(HashSet<string> published, string? value)
    {
        return value is not null && published.Contains(value) ? value : "Unknown";
    }

    private static HashSet<string> ReadConstants(Type type)
    {
        return type.GetFields().Where(field => field.IsLiteral).Select(field => field.GetRawConstantValue())
            .OfType<string>().ToHashSet(StringComparer.Ordinal);
    }

    private sealed class SmokeAssertionException(string message) : Exception(message);
}

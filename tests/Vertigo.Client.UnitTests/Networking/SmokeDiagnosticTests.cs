using System.ServiceModel;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Networking;

public sealed class SmokeDiagnosticTests
{
    private const string FictionalSensitiveDetails =
        "test-token test-password Server=example.test SMTP=test-mail /private/test/key.pem certificate-fixture";

    [Theory]
    [InlineData(true, "Timeout", "TimeoutException")]
    [InlineData(false, "TransportFailure", "CommunicationException")]
    public void Describe_ExternalExceptionWithSensitiveDetails_PrintsOnlyClassifiedFields(
        bool isTimeout, string classification, string exceptionType)
    {
        Exception cause = new IOException(FictionalSensitiveDetails);
        Exception exception = isTimeout
            ? new TimeoutException(FictionalSensitiveDetails, cause)
            : new CommunicationException(FictionalSensitiveDetails, cause);

        string diagnostic = SmokeDiagnostic.Describe("Laboratory operation", exception);

        Assert.Equal($"Laboratory operation: {classification} ({exceptionType}, 0x{exception.HResult:X8})",
            diagnostic);
    }

    [Fact]
    public void Describe_KnownFault_ClassifiesAsBusiness()
    {
        ServiceFault detail = new()
        {
            ErrorCode = ServiceErrorCodes.MatchNotActive,
            MessageKey = ServiceMessageKeys.MatchNotActive
        };
        FaultException<ServiceFault> exception = new(detail, FictionalSensitiveDetails);

        string diagnostic = SmokeDiagnostic.Describe("Private hand", exception);

        Assert.Contains("Business", diagnostic);
    }

    [Fact]
    public void Describe_KnownFault_IncludesPublishedIdentifiers()
    {
        ServiceFault detail = new()
        {
            ErrorCode = ServiceErrorCodes.MatchNotActive,
            MessageKey = ServiceMessageKeys.MatchNotActive
        };
        FaultException<ServiceFault> exception = new(detail, FictionalSensitiveDetails);

        string diagnostic = SmokeDiagnostic.Describe("Private hand", exception);

        Assert.Contains($"Code={ServiceErrorCodes.MatchNotActive} Key={ServiceMessageKeys.MatchNotActive}", diagnostic);
    }

    [Fact]
    public void Describe_KnownFault_OmitsInternalDetails()
    {
        ServiceFault detail = new()
        {
            ErrorCode = ServiceErrorCodes.MatchNotActive,
            MessageKey = ServiceMessageKeys.MatchNotActive
        };
        FaultException<ServiceFault> exception = new(detail, FictionalSensitiveDetails);

        string diagnostic = SmokeDiagnostic.Describe("Private hand", exception);

        Assert.DoesNotContain(FictionalSensitiveDetails, diagnostic);
    }

    [Fact]
    public void Describe_UnknownFault_IncludesDiagnostic()
    {
        ServiceFault detail = new() { ErrorCode = FictionalSensitiveDetails, MessageKey = FictionalSensitiveDetails };
        FaultException<ServiceFault> exception = new(detail, FictionalSensitiveDetails);

        string diagnostic = SmokeDiagnostic.Describe("Private hand", exception);

        Assert.Contains("Code=Unknown Key=Unknown", diagnostic);
    }

    [Fact]
    public void Describe_UnknownFault_ExcludesDiagnostic()
    {
        ServiceFault detail = new() { ErrorCode = FictionalSensitiveDetails, MessageKey = FictionalSensitiveDetails };
        FaultException<ServiceFault> exception = new(detail, FictionalSensitiveDetails);

        string diagnostic = SmokeDiagnostic.Describe("Private hand", exception);

        Assert.DoesNotContain(FictionalSensitiveDetails, diagnostic);
    }

    [Fact]
    public void Describe_LocalAssertion_PreservesTheTestContext()
    {
        Exception exception = SmokeDiagnostic.Assertion("Ready callback was not delivered.");

        string diagnostic = SmokeDiagnostic.Describe("Lobby preparation", exception);

        Assert.Contains("Ready callback was not delivered.", diagnostic);
    }
}

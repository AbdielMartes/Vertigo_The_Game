using System.IdentityModel.Tokens;
using System.Runtime.Serialization;
using System.Security.Authentication;
using System.ServiceModel;
using System.ServiceModel.Security;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UnitTests.Errors;

public sealed class CommunicationFailureClassifierTests
{
    [Fact]
    public void Classify_WrappedCertificateFailure_ReturnsCertificateFailure()
    {
        SecurityTokenValidationException cause = new("Test certificate rejected.");
        CommunicationException exception = new("Test communication failure.", cause);

        FailureKind failure = CommunicationFailureClassifier.Classify(exception);

        Assert.Equal(FailureKind.CertificateFailure, failure);
    }

    [Fact]
    public void Classify_EndpointNotFound_ReturnsServerUnreachable()
    {
        EndpointNotFoundException exception = new("Test endpoint not found.");

        FailureKind failure = CommunicationFailureClassifier.Classify(exception);

        Assert.Equal(FailureKind.ServerUnreachable, failure);
    }

    [Fact]
    public void Classify_ProtocolException_ReturnsProtocolFailure()
    {
        ProtocolException exception = new("Test protocol failure.");

        FailureKind failure = CommunicationFailureClassifier.Classify(exception);

        Assert.Equal(FailureKind.ProtocolFailure, failure);
    }

    [Fact]
    public void Classify_GenericCommunicationException_ReturnsTransportFailure()
    {
        CommunicationException exception = new("Test communication failure.");

        FailureKind failure = CommunicationFailureClassifier.Classify(exception);

        Assert.Equal(FailureKind.TransportFailure, failure);
    }

    [Fact]
    public void Classify_TimeoutException_ReturnsTimeout()
    {
        TimeoutException exception = new("Test timeout.");

        FailureKind failure = CommunicationFailureClassifier.Classify(exception);

        Assert.Equal(FailureKind.Timeout, failure);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Classify_TlsNegotiationFailure_BlocksAutomaticRecovery(bool wrapped)
    {
        SecurityNegotiationException cause = new("Test TLS failure.", new AuthenticationException("Test handshake."));
        Exception input = wrapped ? new CommunicationException("Test communication failure.", cause) : cause;

        FailureKind failure = CommunicationFailureClassifier.Classify(input);

        Assert.Equal(FailureKind.SecurityFailure, failure);
        Assert.False(CommunicationFailureClassifier.CanReconnect(failure));
    }

    [Fact]
    public void Classify_ProtocolWithQuotaCause_PreservesQuotaWithoutAutomaticRecovery()
    {
        ProtocolException input = new("Test protocol wrapper.", new QuotaExceededException("Test quota."));

        FailureKind failure = CommunicationFailureClassifier.Classify(input);

        Assert.Equal(FailureKind.MessageLimit, failure);
        Assert.False(CommunicationFailureClassifier.CanReconnect(failure));
    }

    [Theory]
    [InlineData(FailureKind.SerializationFailure)]
    [InlineData(FailureKind.ChannelFaulted)]
    [InlineData(FailureKind.ChannelClosed)]
    public void Classify_WrappedCommunicationCause_DistinguishesRecoveryPolicy(FailureKind expected)
    {
        Exception cause = expected switch
        {
            FailureKind.SerializationFailure => new SerializationException("Test serialization."),
            FailureKind.ChannelFaulted => new CommunicationObjectFaultedException("Test faulted channel."),
            _ => new CommunicationObjectAbortedException("Test aborted channel.")
        };

        CommunicationException wrapper = new("Test wrapper.", cause);
        FailureKind actual = CommunicationFailureClassifier.Classify(wrapper);

        Assert.Equal(expected, actual);
        Assert.Equal(expected != FailureKind.SerializationFailure, CommunicationFailureClassifier.CanReconnect(actual));
    }
}

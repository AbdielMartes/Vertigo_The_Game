using System.IdentityModel.Tokens;
using System.Runtime.Serialization;
using System.Security.Authentication;
using System.ServiceModel;
using System.ServiceModel.Security;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Errors;

public sealed class CommunicationFailureClassifierTests
{
    [Theory]
    [InlineData(ServiceErrorCodes.DependencyUnavailable, FailureKind.DependencyUnavailable)]
    [InlineData(ServiceErrorCodes.Unauthorized, FailureKind.Unexpected)]
    [InlineData(ServiceErrorCodes.UnexpectedError, FailureKind.Unexpected)]
    public void Classify_ServiceFault_MatchesResult(string code, FailureKind expected)
    {
        FaultException<ServiceFault> fault = new(new ServiceFault
        {
            ErrorCode = code,
            MessageKey = ServiceMessageKeys.DependencyUnavailable
        });

        FailureKind result = CommunicationFailureClassifier.Classify(fault);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.DependencyUnavailable, FailureKind.DependencyUnavailable)]
    [InlineData(ServiceErrorCodes.Unauthorized, FailureKind.Unexpected)]
    [InlineData(ServiceErrorCodes.UnexpectedError, FailureKind.Unexpected)]
    public void Classify_ServiceFault_MatchesCanReconnect(string code, FailureKind expected)
    {
        FaultException<ServiceFault> fault = new(new ServiceFault
        {
            ErrorCode = code,
            MessageKey = ServiceMessageKeys.DependencyUnavailable
        });

        FailureKind result = CommunicationFailureClassifier.Classify(fault);

        Assert.Equal(
            expected == FailureKind.DependencyUnavailable,
            CommunicationFailureClassifier.CanReconnect(result));
    }

    [Theory]
    [InlineData(ServiceErrorCodes.DependencyUnavailable)]
    [InlineData(ServiceErrorCodes.Unauthorized)]
    [InlineData(ServiceErrorCodes.UnexpectedError)]
    public void Classify_ServiceFault_RejectsIsTransportFailure(string code)
    {
        FaultException<ServiceFault> fault = new(new ServiceFault
        {
            ErrorCode = code,
            MessageKey = ServiceMessageKeys.DependencyUnavailable
        });

        FailureKind result = CommunicationFailureClassifier.Classify(fault);

        Assert.False(CommunicationFailureClassifier.IsTransportFailure(fault));
    }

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
    public void Classify_TlsNegotiationFailure_MatchesFailureSecurityFailure(bool wrapped)
    {
        SecurityNegotiationException cause = new("Test TLS failure.", new AuthenticationException("Test handshake."));
        Exception input = wrapped ? new CommunicationException("Test communication failure.", cause) : cause;

        FailureKind failure = CommunicationFailureClassifier.Classify(input);

        Assert.Equal(FailureKind.SecurityFailure, failure);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Classify_TlsNegotiationFailure_RejectsCanReconnect(bool wrapped)
    {
        SecurityNegotiationException cause = new("Test TLS failure.", new AuthenticationException("Test handshake."));
        Exception input = wrapped ? new CommunicationException("Test communication failure.", cause) : cause;

        FailureKind failure = CommunicationFailureClassifier.Classify(input);

        Assert.False(CommunicationFailureClassifier.CanReconnect(failure));
    }

    [Fact]
    public void Classify_ProtocolWithQuotaCause_MatchesFailureMessageLimit()
    {
        ProtocolException input = new("Test protocol wrapper.", new QuotaExceededException("Test quota."));

        FailureKind failure = CommunicationFailureClassifier.Classify(input);

        Assert.Equal(FailureKind.MessageLimit, failure);
    }

    [Fact]
    public void Classify_ProtocolWithQuotaCause_RejectsCanReconnect()
    {
        ProtocolException input = new("Test protocol wrapper.", new QuotaExceededException("Test quota."));

        FailureKind failure = CommunicationFailureClassifier.Classify(input);

        Assert.False(CommunicationFailureClassifier.CanReconnect(failure));
    }

    [Theory]
    [InlineData(FailureKind.SerializationFailure)]
    [InlineData(FailureKind.ChannelFaulted)]
    [InlineData(FailureKind.ChannelClosed)]
    public void Classify_WrappedCommunicationCause_MatchesActual(FailureKind expected)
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
    }

    [Theory]
    [InlineData(FailureKind.SerializationFailure)]
    [InlineData(FailureKind.ChannelFaulted)]
    [InlineData(FailureKind.ChannelClosed)]
    public void Classify_WrappedCommunicationCause_MatchesCanReconnect(FailureKind expected)
    {
        Exception cause = expected switch
        {
            FailureKind.SerializationFailure => new SerializationException("Test serialization."),
            FailureKind.ChannelFaulted => new CommunicationObjectFaultedException("Test faulted channel."),
            _ => new CommunicationObjectAbortedException("Test aborted channel.")
        };

        CommunicationException wrapper = new("Test wrapper.", cause);
        FailureKind actual = CommunicationFailureClassifier.Classify(wrapper);

        Assert.Equal(expected != FailureKind.SerializationFailure, CommunicationFailureClassifier.CanReconnect(actual));
    }
}

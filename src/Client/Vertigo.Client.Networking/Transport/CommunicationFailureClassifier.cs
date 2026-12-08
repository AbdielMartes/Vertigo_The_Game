using System.IdentityModel.Tokens;
using System.Net.Sockets;
using System.Runtime.Serialization;
using System.Security.Authentication;
using System.ServiceModel;
using System.ServiceModel.Security;
using System.Xml;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Transport;

public static class CommunicationFailureClassifier
{
    public static FailureKind Classify(Exception exception)
    {
        ArgumentNullException.ThrowIfNull(exception);
        return exception switch
        {
            ActiveServerConnection.ConfirmedOutage outage => outage.Failure,
            FaultException<ServiceFault> { Detail.ErrorCode: ServiceErrorCodes.DependencyUnavailable }
                => FailureKind.DependencyUnavailable,
            _ => ClassifyTransportChain(exception)
        };
    }

    public static bool IsTransportFailure(Exception exception)
    {
        return Classify(exception) is not (FailureKind.Unexpected or FailureKind.DependencyUnavailable);
    }

    public static bool HasUnconfirmedOutcome(Exception exception)
    {
        return exception is not ActiveServerConnection.ConfirmedOutage
            && (Classify(exception) is FailureKind.Timeout or FailureKind.TransportFailure
                or FailureKind.ChannelClosed or FailureKind.ChannelFaulted or FailureKind.DependencyUnavailable);
    }

    public static bool CanReconnect(FailureKind failure)
    {
        return failure is FailureKind.ServerUnreachable or FailureKind.TransportFailure or FailureKind.Timeout
            or FailureKind.ChannelFaulted or FailureKind.ChannelClosed or FailureKind.DependencyUnavailable;
    }

    private static FailureKind ClassifyTransportChain(Exception exception)
    {
        FailureKind failure = FailureKind.Unexpected;
        for (Exception? cause = exception; cause is not null && cause is not FaultException;
             cause = cause.InnerException)
        {
            FailureKind candidate = ClassifyCause(cause);
            if (GetPriority(candidate) > GetPriority(failure))
            {
                failure = candidate;
            }
        }

        return failure;
    }

    private static int GetPriority(FailureKind failure)
    {
        return failure switch
        {
            FailureKind.ConfigurationFailure => 7,
            FailureKind.ServerIdentityFailure => 6,
            FailureKind.CertificateFailure => 5,
            FailureKind.MessageLimit => 4,
            FailureKind.SecurityFailure => 3,
            FailureKind.TransportFailure => 1,
            FailureKind.Unexpected => 0,
            _ => 2
        };
    }

    private static FailureKind ClassifyCause(Exception exception)
    {
        return ClassifySecurityOrConfiguration(exception) ?? ClassifyTransportOrSerialization(exception);
    }

    private static FailureKind? ClassifySecurityOrConfiguration(Exception exception)
    {
        return exception switch
        {
            ServerIdentityException => FailureKind.ServerIdentityFailure,
            SecurityTokenValidationException => FailureKind.CertificateFailure,
            SecurityNegotiationException or MessageSecurityException or AuthenticationException
                => FailureKind.SecurityFailure,
            ClientTransportConfigurationException => FailureKind.ConfigurationFailure,
            _ => null
        };
    }

    private static FailureKind ClassifyTransportOrSerialization(Exception exception)
    {
        return exception switch
        {
            QuotaExceededException => FailureKind.MessageLimit,
            TimeoutException => FailureKind.Timeout,
            EndpointNotFoundException => FailureKind.ServerUnreachable,
            ProtocolException => FailureKind.ProtocolFailure,
            SerializationException or XmlException or InvalidDataException => FailureKind.SerializationFailure,
            CommunicationObjectFaultedException => FailureKind.ChannelFaulted,
            CommunicationObjectAbortedException or ObjectDisposedException => FailureKind.ChannelClosed,
            CommunicationException or SocketException => FailureKind.TransportFailure,
            _ => FailureKind.Unexpected
        };
    }
}

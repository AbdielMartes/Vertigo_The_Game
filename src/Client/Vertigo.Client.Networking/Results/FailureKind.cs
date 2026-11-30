namespace Vertigo.Client.Networking.Results;

public enum FailureKind
{
    None,
    Business,
    ServerUnreachable,
    Timeout,
    Unexpected,
    MessageLimit,
    SecurityFailure,
    CertificateFailure,
    ServerIdentityFailure,
    ProtocolFailure,
    SerializationFailure,
    ChannelFaulted,
    ChannelClosed,
    ConfigurationFailure,
    TransportFailure,
    DependencyUnavailable
}

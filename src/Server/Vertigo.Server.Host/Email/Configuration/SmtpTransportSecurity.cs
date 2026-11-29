namespace Vertigo.Server.Host.Email.Configuration;

internal enum SmtpTransportSecurity
{
    None,
    StartTls,
    TlsOnConnect,
    DevelopmentLoopback
}

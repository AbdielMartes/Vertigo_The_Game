using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Microsoft.Extensions.Configuration;
using Vertigo.Contracts.Endpoints;
using Vertigo.Server.CrossCutting.Configuration;

namespace Vertigo.Server.Host.Transport;

internal static class ServerCertificateLoader
{
    private const string PathKey = "Network:Certificate:Path";
    private const string PasswordKey = "Network:Certificate:Password";

    public static X509Certificate2 Load(IConfiguration configuration)
    {
        string path = ReadRequired(configuration, PathKey);
        string password = ReadRequired(configuration, PasswordKey);
        X509Certificate2 certificate = LoadCertificate(path, password);
        bool validated = false;
        try
        {
            if (!certificate.HasPrivateKey)
            {
                throw StartupConfigurationError.Create($"{PathKey} must contain the server's private key.");
            }

            if (!IsValid(certificate))
            {
                throw StartupConfigurationError.Create(
                    $"{PathKey} has an invalid identity, purpose or validity period.");
            }

            validated = true;
        }
        catch (CryptographicException)
        {
            throw StartupConfigurationError.Create($"Invalid X.509 extensions in {PathKey}.");
        }
        finally
        {
            if (!validated)
            {
                certificate.Dispose();
            }
        }

        return certificate;
    }

    private static X509Certificate2 LoadCertificate(string path, string password)
    {
        X509Certificate2 certificate;
        try
        {
            string fullPath = Path.GetFullPath(path, AppContext.BaseDirectory);
            byte[] pfx = File.ReadAllBytes(fullPath);
            try
            {
                certificate = X509CertificateLoader.LoadPkcs12(pfx, password, X509KeyStorageFlags.DefaultKeySet);
            }
            finally
            {
                CryptographicOperations.ZeroMemory(pfx);
            }
        }
        catch (UnauthorizedAccessException)
        {
            throw StartupConfigurationError.Create($"Access to {PathKey} was denied.");
        }
        catch (FileNotFoundException)
        {
            throw StartupConfigurationError.Create($"The certificate file for {PathKey} was not found.");
        }
        catch (DirectoryNotFoundException)
        {
            throw StartupConfigurationError.Create($"The certificate directory for {PathKey} was not found.");
        }
        catch (IOException)
        {
            throw StartupConfigurationError.Create($"Unable to read {PathKey}.");
        }
        catch (ArgumentException)
        {
            throw StartupConfigurationError.Create($"Invalid certificate path at {PathKey}.");
        }
        catch (CryptographicException)
        {
            throw StartupConfigurationError.Create($"Unable to import the PFX. Check {PathKey} and {PasswordKey}.");
        }

        return certificate;
    }

    private static string ReadRequired(IConfiguration configuration, string key)
    {
        string? value = configuration[key];
        if (string.IsNullOrWhiteSpace(value))
        {
            throw StartupConfigurationError.Create($"Missing configuration key {key}.");
        }

        return value;
    }

    private static bool IsValid(X509Certificate2 certificate)
    {
        DateTime now = DateTime.UtcNow;
        return certificate.NotBefore.ToUniversalTime() <= now
            && certificate.NotAfter.ToUniversalTime() >= now
            && ServerCertificateIdentity.IsServerCertificate(certificate);
    }
}

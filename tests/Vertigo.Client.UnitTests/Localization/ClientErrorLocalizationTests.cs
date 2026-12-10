using System.Globalization;
using System.IdentityModel.Tokens;
using System.ServiceModel;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Services;

namespace Vertigo.Client.UnitTests.Localization;

public sealed class ClientErrorLocalizationTests
{
    [Theory]
    [InlineData("es-MX", "No se pudo verificar la conexión segura")]
    [InlineData("en-US", "The secure connection could not be verified")]
    public void FromException_WrappedCertificateFailure_StartsWithPrefix(string culture, string prefix)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            ClientErrorText text = new(new TextLocalizer());
            const string FictitiousSecret = "TEST_CERTIFICATE_PASSWORD";
            SecurityTokenValidationException cause = new(FictitiousSecret);
            CommunicationException failure = new("Test wrapper.", cause);
            _ = ClientResult<bool>.TechnicalFailure(FailureKind.CertificateFailure);

            string visible = text.FromException(failure, "Error.Unknown");

            Assert.StartsWith(prefix, visible, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es-MX")]
    [InlineData("en-US")]
    public void FromException_WrappedCertificateFailure_MatchesFromResult(string culture)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            ClientErrorText text = new(new TextLocalizer());
            const string FictitiousSecret = "TEST_CERTIFICATE_PASSWORD";
            SecurityTokenValidationException cause = new(FictitiousSecret);
            CommunicationException failure = new("Test wrapper.", cause);
            ClientResult<bool> result = ClientResult<bool>.TechnicalFailure(FailureKind.CertificateFailure);

            string visible = text.FromException(failure, "Error.Unknown");

            Assert.Equal(visible, text.FromResult(result, "Error.Unknown"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es-MX")]
    [InlineData("en-US")]
    public void FromException_WrappedCertificateFailure_ExcludesFictitiousSecret(string culture)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            ClientErrorText text = new(new TextLocalizer());
            const string FictitiousSecret = "TEST_CERTIFICATE_PASSWORD";
            SecurityTokenValidationException cause = new(FictitiousSecret);
            CommunicationException failure = new("Test wrapper.", cause);
            ClientResult<bool> result = ClientResult<bool>.TechnicalFailure(FailureKind.CertificateFailure);

            string visible = text.FromException(failure, "Error.Unknown");
            _ = text.FromResult(result, "Error.Unknown");

            Assert.DoesNotContain(FictitiousSecret, visible, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}

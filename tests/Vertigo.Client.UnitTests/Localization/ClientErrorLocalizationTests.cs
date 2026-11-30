using System.Globalization;
using System.IdentityModel.Tokens;
using System.ServiceModel;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Services;

namespace Vertigo.Client.UnitTests.Localization;

public sealed class ClientErrorLocalizationTests
{
    [Theory]
    [InlineData("es-MX", "No se pudo validar el certificado")]
    [InlineData("en-US", "The server certificate could not be validated")]
    public void FromException_WrappedCertificateFailure_MatchesLocalizedResult(string culture, string prefix)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            ClientErrorText text = new(new TextLocalizer());
            const string fictitiousSecret = "TEST_CERTIFICATE_PASSWORD";
            SecurityTokenValidationException cause = new(fictitiousSecret);
            CommunicationException failure = new("Test wrapper.", cause);
            ClientResult<bool> result = ClientResult<bool>.TechnicalFailure(FailureKind.CertificateFailure);

            string visible = text.FromException(failure, "Error.Unknown");

            Assert.StartsWith(prefix, visible, StringComparison.Ordinal);
            Assert.Equal(visible, text.FromResult(result, "Error.Unknown"));
            Assert.DoesNotContain(fictitiousSecret, visible, StringComparison.Ordinal);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}

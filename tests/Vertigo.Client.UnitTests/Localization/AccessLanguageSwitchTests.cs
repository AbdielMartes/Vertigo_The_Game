using System.Globalization;
using Vertigo.Client.UI.Utilities.Localization.Services;

namespace Vertigo.Client.UnitTests.Localization;

public sealed class AccessLanguageSwitchTests
{
    [Fact]
    public void Get_AfterApplicationLanguageChanges_UsesSelectedCultureInsteadOfAmbientCulture()
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            CultureInfo selected = CultureInfo.GetCultureInfo("en");
            TextLocalizer localizer = new(() => selected);

            selected = CultureInfo.GetCultureInfo("es");
            string signInTitle = localizer.Get("Access.SignInTitle");
            string checkConnection = localizer.Get("Connection.Check");

            Assert.Equal("Accede al juego", signInTitle);
            Assert.Equal("Comprobar conexión", checkConnection);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es", "Bienvenidos", "Registrarse")]
    [InlineData("en", "Welcome", "Register")]
    public void Get_AccessLabels_ReturnsExpectedCulture(string cultureName, string title, string register)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            TextLocalizer localizer = new();
            Assert.Equal(title, localizer.Get("Access.Title"));
            Assert.Equal(register, localizer.Get("Access.Register"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}

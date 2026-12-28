using System.Globalization;
using Vertigo.Client.UI.Utilities.Localization.Services;

namespace Vertigo.Client.UnitTests.Localization;

public sealed class AccessLanguageSwitchTests
{
    [Fact]
    public void Get_AfterApplicationLanguageChanges_MatchesSignInTitle()
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            CultureInfo selected = CultureInfo.GetCultureInfo("en");
            TextLocalizer localizer = new(() => selected);

            selected = CultureInfo.GetCultureInfo("es");
            string signInTitle = localizer.Get("Access.SignInTitle");
            _ = localizer.Get("Connection.Checking");

            Assert.Equal("Accede al juego", signInTitle);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void Get_AfterApplicationLanguageChanges_MatchesConnectingStatus()
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en");
            CultureInfo selected = CultureInfo.GetCultureInfo("en");
            TextLocalizer localizer = new(() => selected);

            selected = CultureInfo.GetCultureInfo("es");
            _ = localizer.Get("Access.SignInTitle");
            string connectingStatus = localizer.Get("Connection.Checking");

            Assert.Equal("Conectando…", connectingStatus);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es", "Bienvenidos")]
    [InlineData("en", "Welcome")]
    public void Get_AccessLabels_MatchesGet(string cultureName, string title)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            TextLocalizer localizer = new();

            Assert.Equal(title, localizer.Get("Access.Title"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Theory]
    [InlineData("es", "Registrarse")]
    [InlineData("en", "Register")]
    public void Get_AccessLabels_MatchesLocalizerGet(string cultureName, string register)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            TextLocalizer localizer = new();
            _ = localizer.Get("Access.Title");

            Assert.Equal(register, localizer.Get("Access.Register"));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }
}

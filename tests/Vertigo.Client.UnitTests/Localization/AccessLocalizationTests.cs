using System.Globalization;
using Vertigo.Client.UI.Utilities.Localization.Services;

namespace Vertigo.Client.UnitTests.Localization;

public sealed class AccessLocalizationTests
{
    [Theory]
    [InlineData("es-MX", "Iniciar sesión")]
    [InlineData("en-US", "Sign in")]
    public void Get_AccessLogin_ReturnsLocalizedText(string cultureName, string expected)
    {
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            TextLocalizer localizer = new();

            string actual = localizer.Get("Access.Login");

            Assert.Equal(expected, actual);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    private static readonly string[] Keys =
    [
        "Access.Title", "Access.Description", "Access.Username",
        "Access.Password", "Access.Login", "Access.Guest",
        "Connection.Checking", "Connection.Connected", "Connection.Offline",
        "Access.Progress", "Access.Help", "Access.VisualCaption",
        "Access.SecurityNote", "Access.Brand", "Access.GameSubtitle", "Access.SignInTitle",
        "Access.Exit", "Access.TogglePassword", "Access.Closing"
    ];

    public static TheoryData<string, string> ResourceCases
    {
        get
        {
            TheoryData<string, string> cases = new();
            foreach (string key in Keys)
            {
                cases.Add("es-MX", key);
                cases.Add("en-US", key);
            }

            return cases;
        }
    }

    [Theory]
    [MemberData(nameof(ResourceCases))]
    public void Get_AccessResource_ReturnsNonBlankText(string cultureName, string key)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
        TextLocalizer localizer = new(() => culture);

        string actual = localizer.Get(key);

        Assert.False(string.IsNullOrWhiteSpace(actual));
    }

    [Theory]
    [MemberData(nameof(ResourceCases))]
    public void Get_AccessResource_ReturnsDedicatedText(string cultureName, string key)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
        TextLocalizer localizer = new(() => culture);

        string actual = localizer.Get(key);

        Assert.NotEqual(localizer.Get("Error.Unknown"), actual);
    }
}

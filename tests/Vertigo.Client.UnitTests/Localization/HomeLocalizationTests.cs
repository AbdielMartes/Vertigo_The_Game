using System.Globalization;
using Vertigo.Client.UI.Utilities.Localization.Services;

namespace Vertigo.Client.UnitTests.Localization;

public sealed class HomeLocalizationTests
{
    private static readonly string[] Keys =
    [
        "Home.BrandSubtitle", "Home.Play", "Home.Social",
        "Home.Ranking", "Home.Settings", "Home.Profile",
        "Home.Notifications", "Home.Logout", "Home.Create",
        "Home.Join", "Home.Glossary", "Home.GuestAccount",
        "Home.RegisteredAccount", "Home.NotificationsHelp"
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
    public void Get_HomeResource_ReturnsNonBlankText(string cultureName, string key)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
        TextLocalizer localizer = new(() => culture);

        string actual = localizer.Get(key);

        Assert.False(string.IsNullOrWhiteSpace(actual));
    }

    [Theory]
    [MemberData(nameof(ResourceCases))]
    public void Get_HomeResource_ReturnsTranslatedText(string cultureName, string key)
    {
        CultureInfo culture = CultureInfo.GetCultureInfo(cultureName);
        TextLocalizer localizer = new(() => culture);

        string actual = localizer.Get(key);

        Assert.NotEqual(key, actual);
    }
}

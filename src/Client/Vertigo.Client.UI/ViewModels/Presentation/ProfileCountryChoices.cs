using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Registration;

namespace Vertigo.Client.UI.ViewModels.Presentation;

internal static class ProfileCountryChoices
{
    private static readonly string[] SelectableCodes =
    [
        "MX", "US", "CA", "AR", "BO", "BR", "CL", "CO", "CR", "CU", "EC", "SV", "GT", "HN", "NI",
        "PA", "PY", "PE", "DO", "UY", "VE", "PR", "ES", "PT", "FR", "DE", "IT", "GB", "IE", "NL"
    ];

    internal static IReadOnlyList<ProfileCountryOption> Build(string? storedCountry, ITextLocalizer text)
    {
        string? currentCode = CountryCatalog.Normalize(storedCountry);
        IEnumerable<string> codes = SelectableCodes;
        if (currentCode is not null && !SelectableCodes.Contains(currentCode))
        {
            codes = codes.Append(currentCode);
        }

        var ordered = codes.Select(code => new ProfileCountryOption(code, DisplayName(code, text)))
            .OrderBy(option => option.Name, StringComparer.Create(UiLanguage.SelectedCulture, ignoreCase: true));
        return [new ProfileCountryOption(null, DisplayName(null, text)), .. ordered];
    }

    internal static string DisplayName(string? country, ITextLocalizer text)
    {
        string? code = CountryCatalog.Normalize(country);
        string name = text.Get("Profile.CountryUnspecified");
        if (code is not null)
        {
            name = TextLocalizer.FindTranslation("Country." + code, UiLanguage.SelectedCulture)
                ?? new RegionInfo(code).DisplayName;
        }

        return name;
    }
}

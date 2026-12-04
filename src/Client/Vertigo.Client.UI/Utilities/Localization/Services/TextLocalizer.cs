using System;
using System.Globalization;
using System.Resources;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;

namespace Vertigo.Client.UI.Utilities.Localization.Services;

public sealed class TextLocalizer : ITextLocalizer
{
    private const string ResourceBaseName = "Vertigo.Client.UI.Resources.Localization.Strings";
    private static readonly ResourceManager Resources = new(ResourceBaseName, typeof(TextLocalizer).Assembly);

    private readonly Func<CultureInfo> _getCulture;

    public TextLocalizer() : this(static () => CultureInfo.CurrentUICulture)
    {
    }

    internal TextLocalizer(Func<CultureInfo> getCulture)
    {
        _getCulture = getCulture;
    }

    internal static string? FindTranslation(string key, CultureInfo? culture = null)
    {
        return Resources.GetString(key, culture ?? CultureInfo.CurrentUICulture);
    }

    public string Get(string key)
    {
        CultureInfo culture = _getCulture();
        string? translation = null;
        if (!string.IsNullOrWhiteSpace(key))
        {
            translation = Resources.GetString(key, culture);
        }

        return translation
            ?? Resources.GetString("Error.Unknown", culture)
            ?? "Ocurrió un error.";
    }
}

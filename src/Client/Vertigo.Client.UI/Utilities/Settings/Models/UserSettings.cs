namespace Vertigo.Client.UI.Utilities.Settings.Models;

public sealed record UserSettings
{
    public string Language { get; init; } = "es";

    public string? ServerHost { get; init; }

    public int? ServerPort { get; init; }
}

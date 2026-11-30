using Vertigo.Client.UI.Utilities.Settings.Models;

namespace Vertigo.Client.UI.Utilities.Settings.Interfaces;

public interface IUserSettingsStore
{
    UserSettings Load();
    bool TrySave(UserSettings settings);

    bool TrySaveLanguage(string language);

    bool TrySavePreferences(string language, string? host, int? port);

    bool TrySaveDestination(string? host, int? port);
}

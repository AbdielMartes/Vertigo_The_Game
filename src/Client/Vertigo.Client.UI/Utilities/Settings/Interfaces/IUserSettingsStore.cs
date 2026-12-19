using Vertigo.Client.UI.Utilities.Settings.Models;

namespace Vertigo.Client.UI.Utilities.Settings.Interfaces;

public interface IUserSettingsStore
{
    UserSettings Load();
    bool TrySave(UserSettings settings);

    bool TrySaveLanguage(string language);

    bool TrySaveGeneral(string language, bool fullScreen)
    {
        return TrySave(Load() with { Language = language, IsFullScreen = fullScreen });
    }

    bool TrySaveFullScreen(bool fullScreen)
    {
        return TrySave(Load() with { IsFullScreen = fullScreen });
    }

    bool TrySaveAudio(AudioPreferences audio)
    {
        return TrySave(Load() with { Audio = audio });
    }

    bool TrySavePreferences(string language, string? host, int? port);

    bool TrySaveDestination(string? host, int? port);
}

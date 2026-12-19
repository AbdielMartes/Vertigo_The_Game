namespace Vertigo.Client.UI.Utilities.Settings.Models;

public sealed record AudioPreferences
{
    public const int MinimumVolume = 0;
    public const int MaximumVolume = 100;
    public const int DefaultMusicVolume = 35;
    public const int DefaultEffectsVolume = 60;
    public const int DefaultNotificationVolume = 70;

    public int MusicVolume { get; init; } = DefaultMusicVolume;
    public int EffectsVolume { get; init; } = DefaultEffectsVolume;
    public int NotificationVolume { get; init; } = DefaultNotificationVolume;
    public bool OwnTurnSound { get; init; } = true;
    public bool FriendRequestSound { get; init; } = true;
    public bool LobbyInvitationSound { get; init; } = true;

    public AudioPreferences ResetVolumes()
    {
        return this with
        {
            MusicVolume = DefaultMusicVolume,
            EffectsVolume = DefaultEffectsVolume,
            NotificationVolume = DefaultNotificationVolume
        };
    }

    internal static int ReadVolume(int? value, int fallback)
    {
        return value is >= MinimumVolume and <= MaximumVolume ? value.Value : fallback;
    }
}

using System.Text.Json.Serialization;

namespace Vertigo.Client.UI.Utilities.Settings.Models;

public sealed record AudioPreferences
{
    public const int MinimumVolume = 0;
    public const int MaximumVolume = 100;
    public const int DefaultMusicVolume = 35;
    public const int DefaultEffectsVolume = 60;
    public const int DefaultNotificationVolume = 70;

    internal const string OwnTurnSoundKey = "OwnTurnSound";
    internal const string FriendRequestSoundKey = "FriendRequestSound";
    internal const string LobbyInvitationSoundKey = "LobbyInvitationSound";

    public int MusicVolume { get; init; } = DefaultMusicVolume;
    public int EffectsVolume { get; init; } = DefaultEffectsVolume;
    public int NotificationVolume { get; init; } = DefaultNotificationVolume;
    [JsonPropertyName(OwnTurnSoundKey)]
    public bool IsOwnTurnSoundEnabled { get; init; } = true;
    [JsonPropertyName(FriendRequestSoundKey)]
    public bool IsFriendRequestSoundEnabled { get; init; } = true;
    [JsonPropertyName(LobbyInvitationSoundKey)]
    public bool IsLobbyInvitationSoundEnabled { get; init; } = true;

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

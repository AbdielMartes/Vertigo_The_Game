using Vertigo.Client.UI.Utilities.Audio;
using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Settings;

public sealed class AudioPreferencesTests
{
    [Theory]
    [InlineData("missing")]
    [InlineData("mixed")]
    [InlineData("boundaries")]
    public void Load_LegacyOrInvalidAudio_RestoresEachPreference(string scenario)
    {
        (string json, AudioPreferences expected) = scenario switch
        {
            "missing" => ("""{"Language":"en","ServerPort":20205}""",
                new AudioPreferences { MusicVolume = 35, EffectsVolume = 60, NotificationVolume = 70,
                    IsOwnTurnSoundEnabled = true }),
            "mixed" => (
                """{"Audio":{"MusicVolume":0,"EffectsVolume":101,"NotificationVolume":"bad","OwnTurnSound":false}}""",
                new AudioPreferences { MusicVolume = 0, EffectsVolume = 60, NotificationVolume = 70,
                    IsOwnTurnSoundEnabled = false }),
            "boundaries" => (
                """{"Audio":{"MusicVolume":-1,"EffectsVolume":100,"NotificationVolume":0,"OwnTurnSound":7}}""",
                new AudioPreferences { MusicVolume = 35, EffectsVolume = 100, NotificationVolume = 0,
                    IsOwnTurnSoundEnabled = true }),
            _ => throw new ArgumentOutOfRangeException(nameof(scenario))
        };
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            AudioPreferences actual = new JsonUserSettingsStore(path).Load().Audio;

            Assert.Equal(expected, actual);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_IndependentPreferences_PreservesEndpointAndPersistsAudio()
    {
        string path = Path.GetTempFileName();
        try
        {
            JsonUserSettingsStore store = new(path);
            UserSettings settings = new() { Language = "en", ServerHost = "lab.test", ServerPort = 20205 };
            _ = store.TrySave(settings);
            AudioPreferences audio = new()
            {
                MusicVolume = 0,
                EffectsVolume = 17,
                IsOwnTurnSoundEnabled = false,
                IsFriendRequestSoundEnabled = false,
                IsLobbyInvitationSoundEnabled = false
            };

            _ = store.TrySaveAudio(audio);
            _ = store.TrySaveGeneral("es", true);
            UserSettings actual = new JsonUserSettingsStore(path).Load();

            Assert.Equal(settings with { Language = "es", IsFullScreen = true, Audio = audio }, actual);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void ResetVolumes_MutedVolumeAndDisabledNotice_PreservesNotificationChoices()
    {
        AudioPreferences preferences = new() { MusicVolume = 0, IsOwnTurnSoundEnabled = false };

        AudioPreferences result = preferences.ResetVolumes();

        Assert.Equal(new AudioPreferences { IsOwnTurnSoundEnabled = false }, result);
    }

    [Theory]
    [InlineData("Place", 21)]
    [InlineData("Time", 53)]
    [InlineData("OwnTurn", 0)]
    [InlineData("FriendRequest", 53)]
    [InlineData("LobbyInvitation", 0)]
    public void ReadCueVolume_DistinctVolumesAndToggles_UsesOnlyItsCategory(string cue, int expected)
    {
        AudioPreferences preferences = new()
        {
            MusicVolume = 95, EffectsVolume = 21, NotificationVolume = 53,
            IsOwnTurnSoundEnabled = false, IsLobbyInvitationSoundEnabled = false
        };

        int volume = AudioPlayback.ReadCueVolume(preferences, Enum.Parse<AudioCue>(cue));

        Assert.Equal(expected, volume);
    }

    [Theory]
    [InlineData(0, 0, 1)]
    [InlineData(1, 0, 0)]
    [InlineData(1, 1, 2)]
    [InlineData(2, 1, 1)]
    public void ChooseMatchTrack_PreviousTrackIsExcluded(int previous, int draw, int expected)
    {
        int next = AudioPlayback.ChooseMatchTrack(previous, draw);

        Assert.Equal(expected, next);
    }

    [Fact]
    public void ConfirmMove_CallbackAndReceiptForSameRevision_PlaysOnce()
    {
        List<AudioCue> sounds = [];
        MatchAudioCues match = new(sounds.Add);

        match.ConfirmMove(4, MatchBoardActionKind.MasterPlan);
        match.ConfirmMove(4, MatchBoardActionKind.MasterPlan);
        match.ConfirmMove(3, MatchBoardActionKind.Placement);

        Assert.Equal(new[] { AudioCue.MasterPlan }, sounds);
    }

    [Fact]
    public void ObserveSeconds_RepeatedSamplesOnOwnTurn_PlaysWarningOnce()
    {
        List<AudioCue> sounds = [];
        MatchAudioCues match = new(sounds.Add);
        DateTimeOffset deadline = DateTimeOffset.UnixEpoch.AddSeconds(30);

        match.ObserveTurn(deadline, live: true);
        match.ObserveSeconds(5);
        match.ObserveTurn(deadline, live: true);
        match.ObserveSeconds(4);

        Assert.Equal(new[] { AudioCue.OwnTurn, AudioCue.Time }, sounds);
    }

    [Fact]
    public void ObserveTurn_RecoveredPrivateTurn_DoesNotPlayStartOrWarning()
    {
        List<AudioCue> sounds = [];
        MatchAudioCues match = new(sounds.Add);

        match.ObserveTurn(DateTimeOffset.UnixEpoch.AddSeconds(20), live: false);
        match.ObserveSeconds(5);

        Assert.Empty(sounds);
    }

    [Fact]
    public void ObserveTurn_ResumesWarnedTurn_DoesNotReplayCuesOnNextUpdate()
    {
        List<AudioCue> sounds = [];
        MatchAudioCues match = new(sounds.Add);
        DateTimeOffset original = DateTimeOffset.UnixEpoch.AddSeconds(45);
        DateTimeOffset resumed = original.AddMinutes(1);
        match.ObserveTurn(original, live: true);
        match.ObserveSeconds(5);

        match.ObserveTurn(null, live: false);
        match.ObserveTurn(resumed, live: false);
        match.ObserveTurn(resumed, live: true);
        match.ObserveSeconds(4);

        Assert.Equal(new[] { AudioCue.OwnTurn, AudioCue.Time }, sounds);
    }
}

using System;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.UI.Utilities.Settings.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class SettingsViewModel
{
    private static readonly TimeSpan AudioSaveInterval = TimeSpan.FromMilliseconds(250);
    private readonly DispatcherTimer _audioSaveTimer = new() { Interval = AudioSaveInterval };
    private AudioPreferences _audio = new();
    private bool _audioChanged;

    internal Action<AudioPreferences>? AudioChanged { get; init; }

    public IRelayCommand ResetAudioCommand { get; }

    public double MusicVolume
    {
        get => _audio.MusicVolume;
        set => ChangeAudio(_audio with { MusicVolume = SliderVolume(value) });
    }

    public double EffectsVolume
    {
        get => _audio.EffectsVolume;
        set => ChangeAudio(_audio with { EffectsVolume = SliderVolume(value) });
    }

    public double NotificationVolume
    {
        get => _audio.NotificationVolume;
        set => ChangeAudio(_audio with { NotificationVolume = SliderVolume(value) });
    }

    public bool IsOwnTurnSoundEnabled
    {
        get => _audio.IsOwnTurnSoundEnabled;
        set => ChangeAudio(_audio with { IsOwnTurnSoundEnabled = value });
    }

    public bool IsFriendRequestSoundEnabled
    {
        get => _audio.IsFriendRequestSoundEnabled;
        set => ChangeAudio(_audio with { IsFriendRequestSoundEnabled = value });
    }

    public bool IsLobbyInvitationSoundEnabled
    {
        get => _audio.IsLobbyInvitationSoundEnabled;
        set => ChangeAudio(_audio with { IsLobbyInvitationSoundEnabled = value });
    }

    public string AudioText => _text.Get("Settings.Audio");
    public string MusicVolumeText => _text.Get("Settings.MusicVolume");
    public string EffectsVolumeText => _text.Get("Settings.EffectsVolume");
    public string NotificationVolumeText => _text.Get("Settings.NotificationVolume");
    public string ResetAudioText => _text.Get("Settings.ResetAudio");
    public string MuteHintText => _text.Get("Settings.AudioMuteHint");
    public string NotificationText => _text.Get("Settings.SoundNotifications");
    public string OwnTurnText => _text.Get("Settings.OwnTurnSound");
    public string FriendRequestText => _text.Get("Settings.FriendRequestSound");
    public string LobbyInvitationText => _text.Get("Settings.LobbyInvitationSound");

    internal void SavePendingAudio()
    {
        _audioSaveTimer.Stop();
        if (_audioChanged)
        {
            _audioChanged = !_store.TrySaveAudio(_audio);
            ErrorMessage = _audioChanged ? _text.Get("Settings.SaveFailed") : string.Empty;
        }
    }

    private void InitializeAudio(AudioPreferences preferences)
    {
        _audio = preferences;
        _audioSaveTimer.Tick += (_, _) => SavePendingAudio();
    }

    private void ChangeAudio(AudioPreferences audio)
    {
        if (_audio != audio)
        {
            _audio = audio;
            _audioChanged = true;
            AudioChanged?.Invoke(audio);
            _audioSaveTimer.Stop();
            _audioSaveTimer.Start();
            RefreshText();
        }
    }

    private static int SliderVolume(double value)
    {
        return (int)Math.Clamp(value, AudioPreferences.MinimumVolume, AudioPreferences.MaximumVolume);
    }
}

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Channels;
using System.Threading.Tasks;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Models;
using PlaybackMode = Vertigo.Client.UI.Utilities.Audio.MiniaudioDevice.PlaybackMode;

namespace Vertigo.Client.UI.Utilities.Audio;

internal sealed class AudioPlayback : IDisposable
{
    private const int MaximumEffects = 12;
    private const float FadeStep = 0.1f;
    private const float TrackFadeSeconds = 0.35f;
    private static readonly TimeSpan UpdateInterval = TimeSpan.FromMilliseconds(35);
    private static readonly string AudioDirectory = Path.Combine(AppContext.BaseDirectory, "Assets", "Audio");
    private static readonly string[] MatchTracks = ["childhood", "deja_vu", "day_jobs"];
    private readonly Channel<AudioCue> _pending = Channel.CreateBounded<AudioCue>(new BoundedChannelOptions(
        MaximumEffects) { FullMode = BoundedChannelFullMode.DropOldest, SingleReader = true });
    private readonly CancellationTokenSource _stop = new();
    private readonly HashSet<string> _unavailable = new(StringComparer.Ordinal);
    private readonly List<(AudioCue Cue, nint Handle)> _effects = [];
    private readonly INavigator _navigation;
    private volatile AudioPreferences _preferences = new();
    private volatile bool _wantsMatchMusic;
    private nint _music;
    private bool _isMatchMusic;
    private bool _isMusicPaused;
    private float _musicGain;
    private int _previousMatchTrack = -1;
    private int _disposed;

    public AudioPlayback(INavigator navigation, IUserSettingsStore store)
    {
        _preferences = store.Load().Audio;
        _navigation = navigation;
        _navigation.PageChanged += OnPageChanged;
        _wantsMatchMusic = navigation.CurrentPage == NavigationPage.Match;
        Completion = Task.Run(RunAsync, CancellationToken.None);
    }

    internal Task Completion { get; }

    public void ChangePreferences(AudioPreferences preferences)
    {
        _preferences = preferences;
    }

    public void Play(AudioCue cue)
    {
        if (ReadCueVolume(_preferences, cue) > 0)
        {
            _pending.Writer.TryWrite(cue);
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _navigation.PageChanged -= OnPageChanged;
            _pending.Writer.TryComplete();
            _stop.Cancel();
            _ = Completion.ContinueWith(static (_, state) => ((CancellationTokenSource)state!).Dispose(),
                _stop, CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
        }
    }

    internal static int ReadCueVolume(AudioPreferences preferences, AudioCue cue)
    {
        return cue switch
        {
            AudioCue.OwnTurn => preferences.IsOwnTurnSoundEnabled ? preferences.NotificationVolume : 0,
            AudioCue.FriendRequest => preferences.IsFriendRequestSoundEnabled ? preferences.NotificationVolume : 0,
            AudioCue.LobbyInvitation => preferences.IsLobbyInvitationSoundEnabled ? preferences.NotificationVolume : 0,
            AudioCue.Time => preferences.NotificationVolume,
            _ => preferences.EffectsVolume
        };
    }

    internal static int ChooseMatchTrack(int previous, int draw)
    {
        return previous >= 0 && draw >= previous ? draw + 1 : draw;
    }

    private void OnPageChanged(object? sender, NavigationPage page)
    {
        _wantsMatchMusic = page == NavigationPage.Match;
    }

    private async Task RunAsync()
    {
        try
        {
            _stop.Token.ThrowIfCancellationRequested();
            using MiniaudioDevice device = new();
            using PeriodicTimer timer = new(UpdateInterval);
            try
            {
                while (await timer.WaitForNextTickAsync(_stop.Token).ConfigureAwait(false))
                {
                    UpdateMusic(device);
                    UpdateEffects(device);
                }
            }
            finally
            {
                ReleaseMusic(device);
                foreach (var effect in _effects)
                {
                    device.Release(effect.Handle);
                }
            }
        }
        catch (OperationCanceledException) when (_stop.IsCancellationRequested)
        {
            return;
        }
        catch (Exception ex) when (ex is InvalidOperationException or DllNotFoundException
            or EntryPointNotFoundException or BadImageFormatException or TypeInitializationException
            or NotSupportedException or NotImplementedException)
        {
            ClientDiagnostics.Log.RecordUnexpectedFailure(nameof(AudioPlayback), ex);
        }
    }

    private void UpdateMusic(MiniaudioDevice device)
    {
        bool inMatch = _wantsMatchMusic;
        int volume = _preferences.MusicVolume;
        if (volume == 0)
        {
            SilenceMusic(device, _music != 0 && _isMatchMusic != inMatch);
        }
        else
        {
            PlayAudibleMusic(device, inMatch, volume);
        }
    }

    private void SilenceMusic(MiniaudioDevice device, bool transition)
    {
        if (transition)
        {
            ReleaseMusic(device);
        }
        else if (_music != 0 && !_isMusicPaused)
        {
            _musicGain = 0;
            device.SetVolume(_music, 0);
            device.SetPaused(_music, isPaused: true);
            _isMusicPaused = true;
        }
    }

    private void PlayAudibleMusic(MiniaudioDevice device, bool inMatch, int volume)
    {
        bool transition = _music != 0 && _isMatchMusic != inMatch;
        float target = transition ? 0 : volume / (float)AudioPreferences.MaximumVolume;
        _musicGain = Math.Clamp(target, Math.Max(0, _musicGain - FadeStep), Math.Min(1, _musicGain + FadeStep));
        ReleaseEndedMusic(device, transition);

        if (_music == 0)
        {
            _musicGain = 0;
            StartMusic(device, inMatch);
        }
        else if (_isMusicPaused)
        {
            device.SetPaused(_music, isPaused: false);
            _isMusicPaused = false;
        }

        if (_music != 0)
        {
            float tail = _isMatchMusic ? device.ReadFadeOutGain(_music, TrackFadeSeconds) : 1;
            device.SetVolume(_music, _musicGain * tail);
        }
    }

    private void ReleaseEndedMusic(MiniaudioDevice device, bool transition)
    {
        if (_music != 0 && (transition && _musicGain == 0 || device.HasEnded(_music)))
        {
            ReleaseMusic(device);
        }
    }

    private void ReleaseMusic(MiniaudioDevice device)
    {
        device.Release(_music);
        _music = 0;
        _musicGain = 0;
        _isMusicPaused = false;
    }

    private void StartMusic(MiniaudioDevice device, bool inMatch)
    {
        _isMatchMusic = inMatch;
        if (inMatch)
        {
            int available = _previousMatchTrack < 0 ? MatchTracks.Length : MatchTracks.Length - 1;
            _previousMatchTrack = ChooseMatchTrack(_previousMatchTrack, Random.Shared.Next(available));
        }

        string file = inMatch ? MatchTracks[_previousMatchTrack] : "wednesday_night";
        string path = Path.Combine(AudioDirectory, "Music", file + ".ogg");
        PlaybackMode mode = inMatch ? PlaybackMode.Music : PlaybackMode.LoopingMusic;
        _music = TryPlay(device, path, (_musicGain, mode));
    }

    private void UpdateEffects(MiniaudioDevice device)
    {
        for (int index = _effects.Count - 1; index >= 0; index--)
        {
            var sound = _effects[index];
            if (device.HasEnded(sound.Handle))
            {
                device.Release(sound.Handle);
                _effects.RemoveAt(index);
            }
            else
            {
                device.SetVolume(sound.Handle, ReadCueVolume(_preferences, sound.Cue)
                    / (float)AudioPreferences.MaximumVolume);
            }
        }

        while (_pending.Reader.TryRead(out AudioCue cue) && _effects.Count < MaximumEffects)
        {
            float gain = ReadCueVolume(_preferences, cue) / (float)AudioPreferences.MaximumVolume;
            if (gain <= 0)
            {
                continue;
            }

            string path = Path.Combine(AudioDirectory, "Effects", EffectName(cue) + ".ogg");
            nint handle = TryPlay(device, path, (gain, PlaybackMode.Effect));
            if (handle != 0)
            {
                _effects.Add((cue, handle));
            }
        }
    }

    private nint TryPlay(MiniaudioDevice device, string path, (float Volume, PlaybackMode Mode) playback)
    {
        nint handle = 0;
        if (!_unavailable.Contains(path))
        {
            try
            {
                handle = device.Play(path, playback.Volume, playback.Mode);
            }
            catch (InvalidOperationException ex)
            {
                _unavailable.Add(path);
                ClientDiagnostics.Log.RecordUnexpectedFailure(nameof(TryPlay), ex);
            }
        }

        return handle;
    }

    private static string EffectName(AudioCue cue)
    {
        return cue switch
        {
            AudioCue.OwnTurn => "turn",
            AudioCue.MasterPlan => "master_plan",
            AudioCue.FriendRequest or AudioCue.LobbyInvitation => "notice",
            _ => cue.ToString().ToLowerInvariant()
        };
    }
}

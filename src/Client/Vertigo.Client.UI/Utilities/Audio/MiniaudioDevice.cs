using System;
using System.Runtime.InteropServices;
using AlvorKit;

namespace Vertigo.Client.UI.Utilities.Audio;

internal sealed class MiniaudioDevice : IDisposable
{
    private readonly MaBackend _native = new();
    private nint _engine;
    private nint _manager;

    public MiniaudioDevice()
    {
        _manager = InitializeResourceManager();
        try
        {
            _engine = InitializeEngine();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    internal enum PlaybackMode
    {
        Effect,
        Music,
        LoopingMusic
    }

    public unsafe nint Play(string path, float volume, PlaybackMode mode)
    {
        MaSound* sound = (MaSound*)NativeMemory.AllocZeroed((nuint)sizeof(MaSound));
        try
        {
            MaSoundFlags flags = MaSoundFlags.SoundFlagNoSpatialization
                | (mode == PlaybackMode.Effect ? MaSoundFlags.SoundFlagDecode : MaSoundFlags.SoundFlagStream);
            Check(_native.SoundInitFromFile((MaEngine*)_engine, path, (uint)flags, null, null, sound));
        }
        catch
        {
            NativeMemory.Free(sound);
            throw;
        }

        try
        {
            _native.SoundSetLooping(sound, mode == PlaybackMode.LoopingMusic);
            _native.SoundSetVolume(sound, volume);
            Check(_native.SoundStart(sound));
            return (nint)sound;
        }
        catch
        {
            Release((nint)sound);
            throw;
        }
    }

    public unsafe bool HasEnded(nint sound)
    {
        return _native.SoundAtEnd((MaSound*)sound);
    }

    public unsafe void SetVolume(nint sound, float volume)
    {
        _native.SoundSetVolume((MaSound*)sound, volume);
    }

    public unsafe void SetPaused(nint sound, bool isPaused)
    {
        MaSound* playback = (MaSound*)sound;
        Check(isPaused ? _native.SoundStop(playback) : _native.SoundStart(playback));
    }

    public unsafe float ReadFadeOutGain(nint sound, float seconds)
    {
        float length = 0;
        float cursor = 0;
        bool hasLength = _native.SoundGetLengthInSeconds((MaSound*)sound, (nint)(&length)) == MaResult.Success;
        bool hasCursor = _native.SoundGetCursorInSeconds((MaSound*)sound, (nint)(&cursor)) == MaResult.Success;
        return hasLength && hasCursor ? Math.Clamp((length - cursor) / seconds, 0, 1) : 1;
    }

    public unsafe void Release(nint sound)
    {
        if (sound != 0)
        {
            _native.SoundUninit((MaSound*)sound);
            NativeMemory.Free((void*)sound);
        }
    }

    public unsafe void Dispose()
    {
        if (_engine != 0)
        {
            MaEngine* engine = (MaEngine*)_engine;
            _native.EngineUninit(engine);
            _engine = 0;
            NativeMemory.Free(engine);
        }

        if (_manager != 0)
        {
            MaResourceManager* manager = (MaResourceManager*)_manager;
            _native.ResourceManagerUninit(manager);
            _manager = 0;
            NativeMemory.Free(manager);
        }
    }

    private unsafe nint InitializeResourceManager()
    {
        MaResourceManager* manager = (MaResourceManager*)NativeMemory.AllocZeroed((nuint)sizeof(MaResourceManager));
        try
        {
            MaResourceManagerConfig configuration = _native.ResourceManagerConfigInitVorbis();
            Check(_native.ResourceManagerInit(&configuration, manager));
            return (nint)manager;
        }
        catch
        {
            NativeMemory.Free(manager);
            throw;
        }
    }

    private unsafe nint InitializeEngine()
    {
        MaEngine* engine = (MaEngine*)NativeMemory.AllocZeroed((nuint)sizeof(MaEngine));
        try
        {
            MaEngineConfig configuration = _native.EngineConfigInit();
            configuration.PResourceManager = (MaResourceManager*)_manager;
            Check(_native.EngineInit(&configuration, engine));
            return (nint)engine;
        }
        catch
        {
            NativeMemory.Free(engine);
            throw;
        }
    }

    private static void Check(MaResult result)
    {
        if (result != MaResult.Success)
        {
            throw new InvalidOperationException($"Audio engine returned {result}.");
        }
    }
}

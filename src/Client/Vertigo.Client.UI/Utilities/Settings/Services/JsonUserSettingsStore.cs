using System;
using System.IO;
using System.Text.Json;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Models;

namespace Vertigo.Client.UI.Utilities.Settings.Services;

public sealed class JsonUserSettingsStore : IUserSettingsStore
{
    private readonly string? _path;
    private readonly object _sync = new();

    public JsonUserSettingsStore()
    {
        string localData = Environment.GetFolderPath(
            Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.DoNotVerify);
        if (Path.IsPathFullyQualified(localData))
        {
            _path = Path.Combine(localData, "Vertigo", "settings.json");
        }
        else
        {
            ClientDiagnostics.Log.SettingsStorageFailed(
                nameof(JsonUserSettingsStore), "LocalApplicationDataUnavailable");
        }
    }

    public JsonUserSettingsStore(string path)
    {
        _path = Path.GetFullPath(path);
    }

    public UserSettings Load()
    {
        lock (_sync)
        {
            return Read();
        }
    }

    public bool TrySave(UserSettings settings)
    {
        lock (_sync)
        {
            return Write(settings);
        }
    }

    public bool TrySaveLanguage(string language)
    {
        lock (_sync)
        {
            return Write(Read() with { Language = language });
        }
    }

    public bool TrySaveGeneral(string language, bool fullScreen)
    {
        lock (_sync)
        {
            return Write(Read() with { Language = language, IsFullScreen = fullScreen });
        }
    }

    public bool TrySaveAudio(AudioPreferences audio)
    {
        lock (_sync)
        {
            return Write(Read() with { Audio = audio });
        }
    }

    public bool TrySaveFullScreen(bool fullScreen)
    {
        lock (_sync)
        {
            return Write(Read() with { IsFullScreen = fullScreen });
        }
    }

    public bool TrySavePreferences(string language, string? host, int? port)
    {
        lock (_sync)
        {
            UserSettings current = Read();
            return Write(current with
            {
                Language = language,
                ServerHost = host ?? current.ServerHost,
                ServerPort = port ?? current.ServerPort
            });
        }
    }

    public bool TrySaveDestination(string? host, int? port)
    {
        lock (_sync)
        {
            UserSettings current = Read();
            return (host is null && port is null) || Write(current with
            {
                ServerHost = host ?? current.ServerHost,
                ServerPort = port ?? current.ServerPort
            });
        }
    }

    public static bool IsSupportedLanguage(string? language)
    {
        return language is "es" or "en";
    }

    private UserSettings Read()
    {
        UserSettings result = new();
        try
        {
            if (_path is not null && File.Exists(_path))
            {
                using JsonDocument document = JsonDocument.Parse(File.ReadAllText(_path));
                result = ReadSettings(document.RootElement);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            ClientDiagnostics.Log.SettingsStorageFailed(nameof(Load), ex.GetType().Name);
        }
        return result;
    }

    private static UserSettings ReadSettings(JsonElement root)
    {
        string? language = ReadString(root, nameof(UserSettings.Language));
        return new UserSettings
        {
            Language = language is "en" ? "en" : "es",
            ServerHost = ReadString(root, nameof(UserSettings.ServerHost)),
            ServerPort = ReadInt(root, nameof(UserSettings.ServerPort)),
            IsFullScreen = ReadBool(root, nameof(UserSettings.IsFullScreen)) ?? false,
            Audio = ReadAudio(ReadProperty(root, nameof(UserSettings.Audio)))
        };
    }

    private static AudioPreferences ReadAudio(JsonElement audio)
    {
        return new AudioPreferences
        {
            MusicVolume = AudioPreferences.ReadVolume(ReadInt(audio, nameof(AudioPreferences.MusicVolume)),
                AudioPreferences.DefaultMusicVolume),
            EffectsVolume = AudioPreferences.ReadVolume(ReadInt(audio, nameof(AudioPreferences.EffectsVolume)),
                AudioPreferences.DefaultEffectsVolume),
            NotificationVolume = AudioPreferences.ReadVolume(
                ReadInt(audio, nameof(AudioPreferences.NotificationVolume)),
                AudioPreferences.DefaultNotificationVolume),
            OwnTurnSound = ReadBool(audio, nameof(AudioPreferences.OwnTurnSound)) ?? true,
            FriendRequestSound = ReadBool(audio, nameof(AudioPreferences.FriendRequestSound)) ?? true,
            LobbyInvitationSound = ReadBool(audio, nameof(AudioPreferences.LobbyInvitationSound)) ?? true
        };
    }

    private static JsonElement ReadProperty(JsonElement root, string name)
    {
        return root.ValueKind == JsonValueKind.Object && root.TryGetProperty(name, out JsonElement property)
            ? property : default;
    }

    private static string? ReadString(JsonElement root, string name)
    {
        JsonElement property = ReadProperty(root, name);
        return property.ValueKind == JsonValueKind.String ? property.GetString() : null;
    }

    private static int? ReadInt(JsonElement root, string name)
    {
        JsonElement property = ReadProperty(root, name);
        return property.ValueKind == JsonValueKind.Number && property.TryGetInt32(out int value) ? value : null;
    }

    private static bool? ReadBool(JsonElement root, string name)
    {
        return ReadProperty(root, name).ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            _ => null
        };
    }

    private bool Write(UserSettings settings)
    {
        bool success = false;
        if (_path is not null && IsSupportedLanguage(settings.Language))
        {
            string? tempPath = null;
            try
            {
                string directory = Path.GetDirectoryName(_path)
                    ?? throw new InvalidOperationException("Settings directory was not provided.");
                Directory.CreateDirectory(directory);
                tempPath = _path + "." + Guid.NewGuid().ToString("N") + ".tmp";
                File.WriteAllText(tempPath, JsonSerializer.Serialize(settings));
                File.Move(tempPath, _path, true);
                success = true;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                ClientDiagnostics.Log.SettingsStorageFailed(nameof(Write), ex.GetType().Name);
            }
            finally
            {
                if (tempPath is not null)
                {
                    try
                    {
                        if (File.Exists(tempPath))
                        {
                            File.Delete(tempPath);
                        }
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        ClientDiagnostics.Log.SettingsStorageFailed("RemoveTemporarySettings", ex.GetType().Name);
                    }
                }
            }
        }
        return success;
    }
}

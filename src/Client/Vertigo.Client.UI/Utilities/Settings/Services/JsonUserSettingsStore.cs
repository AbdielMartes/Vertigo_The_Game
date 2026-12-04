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
                UserSettings? stored = JsonSerializer.Deserialize<UserSettings>(File.ReadAllText(_path));
                if (stored is not null)
                {
                    result = IsSupportedLanguage(stored.Language) ? stored : stored with { Language = "es" };
                }
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            ClientDiagnostics.Log.SettingsStorageFailed(nameof(Load), ex.GetType().Name);
        }
        return result;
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

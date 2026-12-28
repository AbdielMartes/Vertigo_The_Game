using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;

namespace Vertigo.Client.UnitTests.Settings;

public sealed class JsonUserSettingsStoreTests
{
    [Fact]
    public void TrySave_DestinationCannotBeReplaced_RemovesTemporarySettings()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();
        try
        {
            string path = Directory.CreateDirectory(Path.Combine(folder.FullName, "settings.json")).FullName;
            JsonUserSettingsStore store = new(path);

            _ = store.TrySave(new UserSettings { Language = "en" });

            Assert.Empty(folder.EnumerateFiles("*.tmp"));
        }
        finally
        {
            folder.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public void TrySave_ValidLanguage_ConfirmsTrySave(string language)
    {
        string folder = Path.Combine(Path.GetTempPath(), "vertigo-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            JsonUserSettingsStore store = new(Path.Combine(folder, "settings.json"));

            Assert.True(store.TrySave(new UserSettings { Language = language }));
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public void TrySave_ValidLanguage_MatchesLanguage(string language)
    {
        string folder = Path.Combine(Path.GetTempPath(), "vertigo-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            JsonUserSettingsStore store = new(Path.Combine(folder, "settings.json"));
            _ = store.TrySave(new UserSettings { Language = language });

            Assert.Equal(language, store.Load().Language);
        }
        finally
        {
            if (Directory.Exists(folder))
            {
                Directory.Delete(folder, true);
            }
        }
    }

    [Fact]
    public void TrySave_ConnectionSettings_ConfirmsTrySave()
    {
        string path = Path.GetTempFileName();
        try
        {
            JsonUserSettingsStore store = new(path);
            UserSettings settings = new() { Language = "en", ServerHost = "192.168.1.100", ServerPort = 8081 };

            Assert.True(store.TrySave(settings));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TrySave_ConnectionSettings_MatchesLoad()
    {
        string path = Path.GetTempFileName();
        try
        {
            JsonUserSettingsStore store = new(path);
            UserSettings settings = new() { Language = "en", ServerHost = "192.168.1.100", ServerPort = 8081 };

            _ = store.TrySave(settings);

            Assert.Equal(settings, store.Load());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TrySave_ConnectionSettings_ConfirmsLoadTrySave()
    {
        string path = Path.GetTempFileName();
        try
        {
            JsonUserSettingsStore store = new(path);
            UserSettings settings = new() { Language = "en", ServerHost = "192.168.1.100", ServerPort = 8081 };

            _ = store.TrySave(settings);
            _ = store.Load();

            Assert.True(store.TrySave(store.Load() with { Language = "es" }));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void TrySave_ConnectionSettings_MatchesStoreLoad()
    {
        string path = Path.GetTempFileName();
        try
        {
            JsonUserSettingsStore store = new(path);
            UserSettings settings = new() { Language = "en", ServerHost = "192.168.1.100", ServerPort = 8081 };

            _ = store.TrySave(settings);
            _ = store.Load();
            _ = store.TrySave(store.Load() with { Language = "es" });

            Assert.Equal(settings with { Language = "es" }, store.Load());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_InvalidJson_ReturnsSpanish()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, "{invalid json");
            JsonUserSettingsStore store = new(path);
            Assert.Equal("es", store.Load().Language);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_LegacyLanguageOnly_MatchesLanguage()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"Language":"en"}""");
            JsonUserSettingsStore store = new(path);

            UserSettings settings = store.Load();

            Assert.Equal("en", settings.Language);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_LegacyLanguageOnly_LeavesUnsetServerHost()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"Language":"en"}""");
            JsonUserSettingsStore store = new(path);

            UserSettings settings = store.Load();

            Assert.Null(settings.ServerHost);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Load_LegacyLanguageOnly_LeavesUnsetServerPort()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"Language":"en"}""");
            JsonUserSettingsStore store = new(path);

            UserSettings settings = store.Load();

            Assert.Null(settings.ServerPort);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Save_IndependentEditsRunConcurrently_ConfirmsTrySave()
    {
        string path = Path.GetTempFileName();
        try
        {
            JsonUserSettingsStore store = new(path);

            Assert.True(store.TrySave(new UserSettings()));

            _ = await Task.WhenAll(Task.Run(() => store.TrySaveGeneral("en", true)),
                Task.Run(() => store.TrySaveAudio(new AudioPreferences { MusicVolume = 10 })));
            _ = store.Load();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Save_IndependentEditsRunConcurrently_ExcludesSaved()
    {
        string path = Path.GetTempFileName();
        try
        {
            JsonUserSettingsStore store = new(path);
            File.WriteAllText(path, """{"ServerHost":"vertigo.lan","ServerPort":18081}""");

            bool[] saved = await Task.WhenAll(Task.Run(() => store.TrySaveGeneral("en", true)),
                Task.Run(() => store.TrySaveAudio(new AudioPreferences { MusicVolume = 10 })));

            Assert.DoesNotContain(saved, value => !(value));
            _ = store.Load();
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Save_IndependentEditsRunConcurrently_MatchesLoad()
    {
        string path = Path.GetTempFileName();
        try
        {
            JsonUserSettingsStore store = new(path);
            File.WriteAllText(path, """{"ServerHost":"vertigo.lan","ServerPort":18081}""");

            _ = await Task.WhenAll(Task.Run(() => store.TrySaveGeneral("en", true)),
                Task.Run(() => store.TrySaveAudio(new AudioPreferences { MusicVolume = 10 })));

            Assert.Equal(new UserSettings
            {
                Language = "en", IsFullScreen = true, ServerHost = "vertigo.lan", ServerPort = 18081,
                Audio = new AudioPreferences { MusicVolume = 10 }
            }, store.Load());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_DirectoryIsReadOnly_ConfirmsTrySave()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();
        string path = Path.Combine(folder.FullName, "settings.json");
        JsonUserSettingsStore store = new(path);
        UserSettings before = new() { ServerHost = "first.example", ServerPort = 8081 };

        Assert.True(store.TrySave(before));
    }

    [Fact]
    public void Save_DirectoryIsReadOnly_RejectsSaved()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();
        string path = Path.Combine(folder.FullName, "settings.json");
        JsonUserSettingsStore store = new(path);
        UserSettings before = new() { ServerHost = "first.example", ServerPort = 8081 };
        _ = store.TrySave(before);

        bool saved;
        UserSettings observed;
        if (!OperatingSystem.IsWindows())
        {
            UnixFileMode original = File.GetUnixFileMode(folder.FullName);
            try
            {
                File.SetUnixFileMode(folder.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);

                saved = store.TrySaveGeneral("en", true);
                observed = store.Load();
            }
            finally
            {
                File.SetUnixFileMode(folder.FullName, original);
            }
        }
        else
        {
            using FileStream locked = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

            saved = store.TrySaveGeneral("en", true);
            observed = store.Load();
        }

        folder.Delete(recursive: true);

        Assert.False(saved);
    }

    [Fact]
    public void Save_DirectoryIsReadOnly_MatchesObserved()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();
        string path = Path.Combine(folder.FullName, "settings.json");
        JsonUserSettingsStore store = new(path);
        UserSettings before = new() { ServerHost = "first.example", ServerPort = 8081 };
        _ = store.TrySave(before);

        bool saved;
        UserSettings observed;
        if (!OperatingSystem.IsWindows())
        {
            UnixFileMode original = File.GetUnixFileMode(folder.FullName);
            try
            {
                File.SetUnixFileMode(folder.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);

                saved = store.TrySaveGeneral("en", true);
                observed = store.Load();
            }
            finally
            {
                File.SetUnixFileMode(folder.FullName, original);
            }
        }
        else
        {
            using FileStream locked = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

            saved = store.TrySaveGeneral("en", true);
            observed = store.Load();
        }

        folder.Delete(recursive: true);

        Assert.Equal(before, observed);
    }

    [Fact]
    public void TrySave_UnsupportedLanguage_RejectsSave()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        JsonUserSettingsStore store = new(path);
        Assert.False(store.TrySave(new UserSettings { Language = "fr" }));
    }

    [Fact]
    public void TrySave_UnsupportedLanguage_DoesNotCreateFile()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        JsonUserSettingsStore store = new(path);

        store.TrySave(new UserSettings { Language = "fr" });

        Assert.False(File.Exists(path));
    }

    [Fact]
    public void Load_MissingFile_ReturnsSpanish()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        JsonUserSettingsStore store = new(path);
        Assert.Equal("es", store.Load().Language);
    }
}

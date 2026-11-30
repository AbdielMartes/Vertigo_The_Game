using System;
using System.IO;
using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Xunit;

namespace Vertigo.Client.UnitTests.Settings;

public sealed class JsonUserSettingsStoreTests
{
    [Theory]
    [InlineData("es")]
    [InlineData("en")]
    public void TrySave_ValidLanguage_Persists(string language)
    {
        string folder = Path.Combine(Path.GetTempPath(), "vertigo-settings-" + Guid.NewGuid().ToString("N"));
        try
        {
            JsonUserSettingsStore store = new(Path.Combine(folder, "settings.json"));
            Assert.True(store.TrySave(new UserSettings { Language = language }));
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
    public void TrySave_ConnectionSettings_PreservesLanguageAndDestination()
    {
        string path = Path.GetTempFileName();
        try
        {
            JsonUserSettingsStore store = new(path);
            UserSettings settings = new() { Language = "en", ServerHost = "192.168.1.100", ServerPort = 8081 };

            Assert.True(store.TrySave(settings));
            Assert.Equal(settings, store.Load());
            Assert.True(store.TrySave(store.Load() with { Language = "es" }));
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
    public void Load_LegacyLanguageOnly_LeavesConnectionUnset()
    {
        string path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """{"Language":"en"}""");
            JsonUserSettingsStore store = new(path);

            UserSettings settings = store.Load();

            Assert.Equal("en", settings.Language);
            Assert.Null(settings.ServerHost);
            Assert.Null(settings.ServerPort);
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public async Task Save_IndependentEditsRunConcurrently_KeepsBothPreferences()
    {
        string path = Path.GetTempFileName();
        try
        {
            JsonUserSettingsStore store = new(path);
            Assert.True(store.TrySave(new UserSettings()));

            bool[] saved = await Task.WhenAll(Task.Run(() => store.TrySaveLanguage("en")),
                Task.Run(() => store.TrySaveDestination("vertigo.lan", 18081)));

            Assert.All(saved, value => Assert.True(value));
            Assert.Equal(new UserSettings { Language = "en", ServerHost = "vertigo.lan", ServerPort = 18081 },
                store.Load());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void Save_DirectoryIsReadOnly_LeavesPreviousFileIntact()
    {
        DirectoryInfo folder = Directory.CreateTempSubdirectory();
        string path = Path.Combine(folder.FullName, "settings.json");
        JsonUserSettingsStore store = new(path);
        UserSettings before = new() { ServerHost = "first.example", ServerPort = 8081 };
        Assert.True(store.TrySave(before));

        if (!OperatingSystem.IsWindows())
        {
            UnixFileMode original = File.GetUnixFileMode(folder.FullName);
            try
            {
                File.SetUnixFileMode(folder.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);

                Assert.False(store.TrySaveDestination("second.example", 18081));
                Assert.Equal(before, store.Load());
            }
            finally
            {
                File.SetUnixFileMode(folder.FullName, original);
            }
        }
        else
        {
            using FileStream locked = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);

            Assert.False(store.TrySaveDestination("second.example", 18081));
            Assert.Equal(before, store.Load());
        }

        folder.Delete(recursive: true);
    }

    [Fact]
    public void TrySave_UnsupportedLanguage_DoesNotCreateFile()
    {
        string path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "settings.json");
        JsonUserSettingsStore store = new(path);
        Assert.False(store.TrySave(new UserSettings { Language = "fr" }));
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

using System.Globalization;
using System.Net;
using System.Net.Sockets;
using Avalonia.Controls;
using Avalonia.VisualTree;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Contracts.Endpoints;

namespace Vertigo.Client.UnitTests.Interface;

public sealed partial class InterfaceJourneyTests
{
    [Fact]
    public async Task ResetGeneral_EnglishPreferences_RestoresSpanishAndPersistsAcrossRestart()
    {
        var shown = await WithPreferenceFileAsync("""{"Language":"en"}""", async (ui, path) =>
        {
            Control menu = OpenAccessSettings(ui);
            string before = ui.Access.LoginText;
            Button reset = menu.GetVisualDescendants().OfType<Button>()
                .Single(button => ReferenceEquals(button.Command, ui.Settings.ResetGeneralCommand));

            reset.Command!.Execute(null);
            ui.Layout();
            string visible = ui.Access.LoginText;
            return await Task.FromResult((before, visible, new JsonUserSettingsStore(path).Load().Language));
        });

        Assert.Equal(("Sign in", "Iniciar sesión", "es"), shown);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task AccessPreferences_NoServerListener_AppliesAndPersistsChanges(bool audio)
    {
        using Socket endpoint = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
        endpoint.Bind(new IPEndPoint(IPAddress.Loopback, 0));
        int port = ((IPEndPoint)endpoint.LocalEndPoint!).Port;
        var observed = await WithPreferenceFileAsync("""{"Language":"es"}""", async (ui, path) =>
        {
            ui.ConnectionProbe.Run = transport =>
            {
                using Socket client = new(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                try
                {
                    int candidatePort = transport.CreateEndpoint(ServiceEndpoints.AuthServicePath).Uri.Port;
                    client.Connect(IPAddress.Loopback, candidatePort);
                    throw new InvalidOperationException("The fixture port unexpectedly accepted a connection.");
                }
                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.ConnectionRefused)
                {
                    return ClientResult<bool>.TechnicalFailure(FailureKind.ServerUnreachable);
                }
            };
            await ui.InitializeAccessAsync();
            Control menu = OpenAccessSettings(ui);

            if (audio)
            {
                AccessSlider(menu, "sldMusicVolume").Value = 12;
                ui.Control<Button>("btnConnectionSettings").Flyout?.Hide();
            }
            else
            {
                ui.Settings.ChooseLanguageCommand.Execute("en");
                ui.Layout();
            }

            return (ui.Access.Connection.HasAvailabilityError, ui.Access.LoginText,
                new JsonUserSettingsStore(path).Load(), audio && ui.AppliedAudio.LastOrDefault()?.MusicVolume == 12);
        }, port.ToString(CultureInfo.InvariantCulture));

        UserSettings stored = new()
        {
            Language = audio ? "es" : "en",
            Audio = audio ? new AudioPreferences { MusicVolume = 12 } : new AudioPreferences()
        };
        Assert.Equal((true, audio ? "Iniciar sesión" : "Sign in", stored, audio), observed);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task OpenAccessSettings_UnsupportedLanguageOrCorruptFile_UsesSafeDefaults(bool corrupt)
    {
        string json = corrupt ? """{"Language":"en","Audio":{""" : """{"Language":"fr"}""";
        var readings = await WithPreferenceFileAsync(json, (ui, _) =>
        {
            Control menu = OpenAccessSettings(ui);

            return Task.FromResult((ui.Access.LoginText, HasPopupText(menu, "AJUSTES"),
                AccessSlider(menu, "sldMusicVolume").Value, AccessSlider(menu, "sldEffectsVolume").Value,
                AccessSlider(menu, "sldNotificationVolume").Value));
        });

        Assert.Equal(("Iniciar sesión", true, 35d, 60d, 70d), readings);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task SavePreferences_ReadOnlyDirectory_ShowsFailureAndPreservesSettings(bool audio)
    {
        var observed = await WithPreferenceFileAsync("""{"Language":"en"}""", async (ui, path) =>
        {
            Control menu = OpenAccessSettings(ui);
            UserSettings before = new JsonUserSettingsStore(path).Load();
            string folder = Path.GetDirectoryName(path)!;
            UnixFileMode original = OperatingSystem.IsWindows() ? default : File.GetUnixFileMode(folder);
            using FileStream? locked = OperatingSystem.IsWindows()
                ? new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read) : null;
            if (!OperatingSystem.IsWindows())
            {
                File.SetUnixFileMode(folder, UnixFileMode.UserRead | UnixFileMode.UserExecute);
            }

            try
            {
                await AttemptPreferenceChangeAsync(ui, menu, audio);
                bool displayed = HasPopupText(menu, "Could not save preferences on this device.");
                ui.Control<Button>("btnConnectionSettings").Flyout?.Hide();
                Control reopened = OpenAccessSettings(ui);
                bool savedBefore = before == new JsonUserSettingsStore(path).Load();
                return (displayed, HasPopupText(reopened, "SETTINGS"), savedBefore);
            }
            finally
            {
                if (!OperatingSystem.IsWindows())
                {
                    File.SetUnixFileMode(folder, original);
                }
            }
        });

        Assert.Equal((true, true, true), observed);
    }

    private static async Task AttemptPreferenceChangeAsync(InterfaceSession ui, Control menu, bool audio)
    {
        if (audio)
        {
            TaskCompletionSource notified = new(TaskCreationOptions.RunContinuationsAsynchronously);
            ui.Settings.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(SettingsViewModel.ErrorMessage))
                {
                    notified.TrySetResult();
                }
            };
            AccessSlider(menu, "sldMusicVolume").Value = 11;
            await notified.Task.WaitAsync(TimeSpan.FromSeconds(3));
        }
        else
        {
            ui.Settings.ChooseLanguageCommand.Execute("es");
        }

        ui.Layout();
    }

    private static bool HasPopupText(Control menu, string value)
    {
        return menu.GetVisualDescendants().OfType<TextBlock>()
            .Any(text => text.IsEffectivelyVisible && text.Text == value);
    }

    private static async Task<T> WithPreferenceFileAsync<T>(string json, Func<InterfaceSession, string, Task<T>> read,
        string port = "20205")
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        CultureInfo previous = CultureInfo.CurrentUICulture;
        CultureInfo? fallback = CultureInfo.DefaultThreadCurrentUICulture;
        try
        {
            string path = Path.Combine(directory.FullName, "settings.json");
            File.WriteAllText(path, json);
            return await ReadAsync(ui => read(ui, path),
                () => new InterfaceSession(new JsonUserSettingsStore(path), port));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
            CultureInfo.DefaultThreadCurrentUICulture = fallback;
            directory.Delete(recursive: true);
        }
    }
}

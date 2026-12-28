using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using System.Globalization;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.Views;
using Vertigo.Contracts.Models;

using NavigationPage = Vertigo.Client.Core.Navigation.NavigationPage;

namespace Vertigo.Client.UnitTests.Interface;

public sealed partial class InterfaceJourneyTests
{
    public static TheoryData<string, bool, bool> AccessWindowModes => new()
    {
        { "es", false, false }, { "es", false, true },
        { "en", false, false }, { "en", false, true },
        { "en", true, false }, { "en", true, true },
        { "es", true, false }, { "es", true, true }
    };

    [Theory]
    [MemberData(nameof(AccessWindowModes))]
    public async Task OpenAccessSettings_GivenLanguageAndWindowMode_FitsAllControls(
        string language, bool compact, bool fullScreen)
    {
        (bool Fits, string Details) result = await ReadAsync(ui =>
        {
            ui.Window.Width = compact ? 1024 : 1280;
            ui.Window.Height = compact ? 650 : 720;
            ui.Settings.IsFullScreen = fullScreen;
            ui.Layout();
            Control menu = OpenAccessSettings(ui);
            return Task.FromResult(FitsAccessMenu(ui, menu));
        }, language);

        Assert.True(result.Fits, result.Details);
    }

    [Fact]
    public async Task OpenAccessSettings_BeforeAuthentication_LeavesTechnicalEditorsAbsent()
    {
        int inputs = await ReadAsync(ui =>
        {
            Control menu = OpenAccessSettings(ui);
            return Task.FromResult(menu.GetVisualDescendants().OfType<TextBox>().Count());
        });

        Assert.Equal(0, inputs);
    }

    [Fact]
    public async Task InitializeAccess_WithExternalDestination_ConnectsBeforeAuthentication()
    {
        bool connected = await ReadAsync(async ui =>
        {
            bool before = ui.Access.Connection.IsConnectedStatus;

            await ui.InitializeAccessAsync();

            return !before && ui.Access.Connection.IsConnectedStatus;
        });

        Assert.True(connected);
    }

    [Fact]
    public async Task InitializeAccess_WithExternalDestination_DoesNotCreateGuestSession()
    {
        int guestCalls = await ReadAsync(async ui =>
        {
            await ui.InitializeAccessAsync();

            return ui.Sessions.GuestCalls;
        });

        Assert.Equal(0, guestCalls);
    }

    [Fact]
    public async Task SetFullScreen_FromAccessPopup_ChangesWindowState()
    {
        WindowState state = await ReadAsync(ui =>
        {
            Control menu = OpenAccessSettings(ui);
            CheckBox toggle = menu.GetVisualDescendants().OfType<CheckBox>()
                .Single(control => control.Name == "chkAccessFullScreen");

            toggle.IsChecked = true;

            return Task.FromResult(ui.Window.WindowState);
        });

        Assert.Equal(WindowState.FullScreen, state);
    }

    [Fact]
    public async Task ChooseLanguage_FromAccessPreferences_SavesTheLanguage()
    {
        var store = new Networking.AccessConnectionTests.SettingsStub();
        string language = await ReadAsync(ui =>
        {
            CultureInfo previous = CultureInfo.CurrentUICulture;
            CultureInfo? fallback = CultureInfo.DefaultThreadCurrentUICulture;
            try
            {
                ui.Settings.ChooseLanguageCommand.Execute("en");

                return Task.FromResult(store.Load().Language);
            }
            finally
            {
                CultureInfo.CurrentUICulture = previous;
                CultureInfo.DefaultThreadCurrentUICulture = fallback;
            }
        }, store: store);

        Assert.Equal("en", language);
    }

    [Fact]
    public async Task ChangeVolume_BeforeAuthentication_AppliesEachMutedCategoryIndependently()
    {
        AudioPreferences[] updates = await ReadAsync(ui =>
        {
            Control menu = OpenAccessSettings(ui);

            AccessSlider(menu, "sldMusicVolume").Value = 0;
            AccessSlider(menu, "sldEffectsVolume").Value = 0;
            AccessSlider(menu, "sldNotificationVolume").Value = 0;

            return Task.FromResult(ui.AppliedAudio.ToArray());
        });

        Assert.Equal(new[]
        {
            new AudioPreferences { MusicVolume = 0 },
            new AudioPreferences { MusicVolume = 0, EffectsVolume = 0 },
            new AudioPreferences { MusicVolume = 0, EffectsVolume = 0, NotificationVolume = 0 }
        }, updates);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ChangeVolume_AfterEnteringHomeAndReturningToAccess_PreservesSharedPreference(bool guest)
    {
        double volume = await ReadAsync(async ui =>
        {
            Control menu = OpenAccessSettings(ui);
            AccessSlider(menu, "sldMusicVolume").Value = 18;
            ui.Control<Button>("btnConnectionSettings").Flyout?.Hide();
            await ui.InitializeAccessAsync();

            await EnterHomeAsync(ui, guest);
            ui.Navigation.NavigateTo(NavigationPage.Settings);
            ui.Layout();
            ui.Click(ui.Button(ui.Settings.BackCommand));
            await ui.ClickAsync(ui.Home.LogoutCommand);
            Control restored = OpenAccessSettings(ui);

            return AccessSlider(restored, "sldMusicVolume").Value;
        });

        Assert.Equal(18, volume);
    }

    [Fact]
    public async Task ChangeVolume_ClosingAccessFlyout_PersistsForANewSettingsInstance()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-access-");
        try
        {
            string path = Path.Combine(directory.FullName, "settings.json");
            JsonUserSettingsStore store = new(path);

            double volume = await ReadAsync(ui =>
            {
                Control menu = OpenAccessSettings(ui);
                AccessSlider(menu, "sldMusicVolume").Value = 23;
                ui.Control<Button>("btnConnectionSettings").Flyout?.Hide();
                SettingsViewModel restarted = new(ui.Navigation, new JsonUserSettingsStore(path), ui.Text);
                return Task.FromResult(restarted.MusicVolume);
            }, store: store);

            Assert.Equal(23, volume);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ResetAudio_FromAccess_RestoresDefaultsAndPreservesTheSavedDestination()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory("vertigo-access-");
        try
        {
            JsonUserSettingsStore store = new(Path.Combine(directory.FullName, "settings.json"));
            UserSettings expected = new() { Language = "en", ServerHost = "vertigo.example", ServerPort = 9001 };
            _ = store.TrySave(expected with
            {
                Audio = new AudioPreferences { MusicVolume = 1, EffectsVolume = 2, NotificationVolume = 3 }
            });

            UserSettings actual = await ReadAsync(ui =>
            {
                Control menu = OpenAccessSettings(ui);
                Button reset = menu.GetVisualDescendants().OfType<Button>()
                    .Single(button => ReferenceEquals(button.Command, ui.Settings.ResetAudioCommand));
                reset.Command!.Execute(null);
                ui.Control<Button>("btnConnectionSettings").Flyout?.Hide();
                return Task.FromResult(store.Load());
            }, store: store);

            Assert.Equal(expected, actual);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static async Task EnterHomeAsync(InterfaceSession ui, bool guest)
    {
        if (guest)
        {
            ui.Sessions.Guest = () => ClientResult<UserSession>.Success(ui.SignIn(isGuest: true));
            await ui.ClickAsync(ui.Access.GuestCommand);
        }
        else
        {
            ui.Sessions.Begin = _ => ClientResult<SignInStep>.Success(new SignInStep { Session = ui.SignIn() });
            ui.TypeText(ui.Control<TextBox>("txtAccessUsername"), Username);
            ui.TypeText(ui.Control<TextBox>("txtAccessPassword"), Password);
            await ui.ClickAsync(ui.Access.LoginCommand);
        }
    }

    private static Control OpenAccessSettings(InterfaceSession ui)
    {
        ui.Layout();
        Button gear = ui.Control<Button>("btnConnectionSettings");
        ui.Click(gear);
        Control menu = (gear.Flyout as Flyout)?.Content as Control
            ?? throw new InvalidOperationException("The access settings popup did not open.");
        TopLevel.GetTopLevel(menu)?.UpdateLayout();
        return menu;
    }

    private static Slider AccessSlider(Control menu, string name)
    {
        return menu.GetVisualDescendants().OfType<Slider>().Single(slider => slider.Name == name);
    }

    private static (bool Fits, string Details) FitsAccessMenu(InterfaceSession ui, Control menu)
    {
        ScrollViewer scrolling = menu.GetVisualDescendants().OfType<ScrollViewer>()
            .Single(control => control.Name == "scrollAccessSettings");
        bool hasHeader = menu.GetVisualDescendants().OfType<TextBlock>()
            .Any(block => block.Text == ui.Settings.HeadingText && block.Bounds.Height > 0);
        bool fits = hasHeader && menu.Bounds.Width > 0 && menu.Bounds.Height <= ui.Window.Bounds.Height
            && scrolling.Extent.Height <= scrolling.Viewport.Height + 1;
        return (fits, $"Header={hasHeader}, menu={menu.Bounds}, window={ui.Window.Bounds}, "
            + $"extent={scrolling.Extent}, viewport={scrolling.Viewport}");
    }
}

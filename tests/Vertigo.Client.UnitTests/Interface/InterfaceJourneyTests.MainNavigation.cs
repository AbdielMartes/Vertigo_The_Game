using System.Globalization;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.Views;
using Vertigo.Client.UnitTests.Networking;
using NavigationPage = Vertigo.Client.Core.Navigation.NavigationPage;

namespace Vertigo.Client.UnitTests.Interface;

public sealed partial class InterfaceJourneyTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CloseWindow_WithPendingAudioCleanup_ClosesWhenCleanupSettles(bool fails)
    {
        bool stillVisible = await ReadAsync(async _ =>
        {
            var cleanup = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            MainWindow window = new() { StopAudio = () => cleanup.Task };
            window.Closed += (_, _) => closed.TrySetResult();
            window.Show();

            window.Close();
            if (!window.IsVisible)
            {
                throw new InvalidOperationException("The window closed before the cleanup could settle.");
            }

            if (fails)
            {
                cleanup.SetException(new InvalidOperationException("Synthetic audio cleanup failure."));
            }
            else
            {
                cleanup.SetResult();
            }

            await closed.Task.WaitAsync(TimeSpan.FromSeconds(5));
            return window.IsVisible;
        });

        Assert.False(stillVisible);
    }

    [Fact]
    public async Task NavigateToProtectedPage_WithoutSession_ReturnsToAccess()
    {
        NavigationPage active = await ReadAsync(ui =>
        {
            using MainViewModel main = ui.CreateMainViewModel();

            ui.Navigation.NavigateTo(NavigationPage.Lobby);
            ui.Layout();

            return Task.FromResult(main.CurrentPage);
        });

        Assert.Equal(NavigationPage.Access, active);
    }

    [Fact]
    public async Task CreateMainViewModel_WithActiveSession_OpensHome()
    {
        NavigationPage active = await ReadAsync(ui =>
        {
            ui.SignIn();

            using MainViewModel main = ui.CreateMainViewModel();

            return Task.FromResult(main.CurrentPage);
        });

        Assert.Equal(NavigationPage.Home, active);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task ChooseLanguage_WithMainWindowLifecycle_NotifiesAccessOnlyWhileActive(bool dispose, int expected)
    {
        int notifications = await ReadAsync(ui =>
        {
            using MainViewModel main = ui.CreateMainViewModel();
            if (dispose)
            {
                main.Dispose();
            }

            int raised = 0;
            ui.Access.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(AccessViewModel.LoginText))
                {
                    raised++;
                }
            };
            CultureInfo previous = CultureInfo.CurrentUICulture;
            CultureInfo? fallback = CultureInfo.DefaultThreadCurrentUICulture;
            try
            {
                main.Settings.ChooseLanguageCommand.Execute("en");

                return Task.FromResult(raised);
            }
            finally
            {
                CultureInfo.CurrentUICulture = previous;
                CultureInfo.DefaultThreadCurrentUICulture = fallback;
            }
        });

        Assert.Equal(expected, notifications);
    }

    [Fact]
    public async Task NavigateToHome_FromAccess_SavesPendingAudioPreference()
    {
        AccessConnectionTests.SettingsStub store = new();
        int volume = await ReadAsync(ui =>
        {
            using MainViewModel main = ui.CreateMainViewModel();
            main.Settings.MusicVolume = 11;
            ui.SignIn();

            ui.Navigation.NavigateTo(NavigationPage.Home);

            return Task.FromResult(store.Load().Audio.MusicVolume);
        }, store: store);

        Assert.Equal(11, volume);
    }

    [Fact]
    public async Task NavigateToSettings_FromBackgroundThread_NotifiesCurrentViewModel()
    {
        string? property = await ReadAsync(async ui =>
        {
            ui.SignIn();
            using MainViewModel main = ui.CreateMainViewModel();
            string? changed = null;
            main.PropertyChanged += (_, args) => changed = args.PropertyName;

            await Task.Run(() => ui.Navigation.NavigateTo(NavigationPage.Settings));
            ui.Layout();

            return changed;
        });

        Assert.Equal(nameof(MainViewModel.CurrentViewModel), property);
    }

    [Fact]
    public async Task NavigateToHome_AfterLeavingMatch_ClearsWaitingRoom()
    {
        string code = await ReadAsync(async ui =>
        {
            await OpenWaitingRoomAsync(ui);
            using MainViewModel main = ui.CreateMainViewModel();
            ui.Navigation.NavigateTo(NavigationPage.Match);

            ui.Navigation.NavigateTo(NavigationPage.Home);

            return ui.Lobby.LobbyCode;
        });

        Assert.Empty(code);
    }
}

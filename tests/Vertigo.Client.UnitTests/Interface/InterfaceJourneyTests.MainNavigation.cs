using Vertigo.Client.UI.ViewModels;
using NavigationPage = Vertigo.Client.Core.Navigation.NavigationPage;

namespace Vertigo.Client.UnitTests.Interface;

public sealed partial class InterfaceJourneyTests
{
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

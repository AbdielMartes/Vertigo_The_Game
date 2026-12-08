using System.Globalization;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Social;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;
using static Vertigo.Client.UnitTests.Networking.AccessConnectionTests;
using static Vertigo.Client.UnitTests.Social.LobbyInvitationsViewModelTests;

using NavigationPage = Vertigo.Client.Core.Navigation.NavigationPage;

namespace Vertigo.Client.UnitTests.Interface;

internal sealed class InterfaceSession : IDisposable
{
    private readonly Fixture _connection = new("127.0.0.1", "20205");
    private readonly SocialNotificationSubscription _subscription;
    private readonly HomeNotificationsViewModel _notifications;
    private readonly Dictionary<NavigationPage, ViewModelBase> _pages;
    private INavigationAware? _activePage;

    internal InterfaceSession(string language)
    {
        Text = new TextLocalizer(() => CultureInfo.GetCultureInfo(language));
        ClientErrorText errors = new(Text);
        Social.HomeNotificationsTests.Guard guard = new(_connection.Session);
        UiNavigationContext ui = new(Navigation, new UiServices(errors, Text, guard));
        SocialNavigationContext navigation = new(_connection.Session, ui);
        Access = new AccessViewModel(new AccessContext(Sessions, ui, _connection.Session),
            new AccountStub(), _connection.View);
        Social.HomeNotificationsTests.ServicesStub services = new();
        SocialOperation operation = new(_connection.Session, guard, errors);
        _subscription = new SocialNotificationSubscription(_connection.Session, services);
        _notifications = new HomeNotificationsViewModel(_subscription,
            new PendingSocialNotifications(services, services, operation), navigation);
        Lobby = new LobbyViewModel(LobbyClient, Chat, new LobbyContext(_connection.Session, ui,
            new MatchViewModel(Text)));
        Play = new PlayViewModel(navigation, Lobby, LobbyClient);
        LobbyInvitationsViewModel invitations = new(services, operation, new LobbyInvitationContext(Lobby, Text));
        Social = new SocialViewModel(new FriendsViewModel(services, operation, Text),
            new BlockedPlayersViewModel(services, operation, Text),
            new SocialViewModelContext(invitations, navigation, _subscription));
        HomeViewModel home = new(new HomeContext(Sessions, navigation, Social), Play, _notifications);
        _pages = new()
        {
            [NavigationPage.Access] = Access,
            [NavigationPage.Home] = home,
            [NavigationPage.Play] = Play,
            [NavigationPage.Lobby] = Lobby,
            [NavigationPage.Social] = Social
        };
        Navigation.PageChanged += OnPageChanged;
    }

    internal Navigator Navigation { get; } = new();
    internal AccessStub Sessions { get; } = new();
    internal AccessViewModel Access { get; }
    internal HomeViewModel Home => (HomeViewModel)_pages[NavigationPage.Home];
    internal PlayViewModel Play { get; }
    internal LobbyViewModel Lobby { get; }
    internal SocialViewModel Social { get; }
    internal FakeLobbyClient LobbyClient { get; } = new();
    internal FakeChatClient Chat { get; } = new();
    internal TextLocalizer Text { get; }
    internal Window Window { get; } = new() { Width = 1280, Height = 800 };

    internal void Open()
    {
        Window.Content = Access;
        Window.Show();
        Layout();
    }

    internal Task InitializeAccessAsync()
    {
        return _connection.View.InitializeAsync();
    }

    internal UserSession SignIn(bool isGuest = false)
    {
        UserSession session = new()
        {
            PlayerId = Guid.NewGuid(),
            Token = "fixture-session",
            Username = "Builder",
            IsGuest = isGuest,
            ExpiresAt = DateTime.UtcNow.AddHours(1)
        };
        _connection.Session.SetSession(session);
        return session;
    }

    internal T Control<T>(string name) where T : Control
    {
        return Window.GetVisualDescendants().OfType<T>().Single(control => control.Name == name);
    }

    internal Button Button(ICommand command)
    {
        return Window.GetVisualDescendants().OfType<Button>()
            .Single(button => ReferenceEquals(button.Command, command));
    }

    internal void TypeText(TextBox editor, string text)
    {
        editor.Focus();
        Window.KeyTextInput(text);
        Layout();
    }

    internal void Click(Control control)
    {
        control.BringIntoView();
        Layout();
        Point point = control.TranslatePoint(control.Bounds.Center - control.Bounds.Position, Window)
            ?? throw new InvalidOperationException("The control is outside the Headless window.");
        Window.MouseDown(point, MouseButton.Left);
        Window.MouseUp(point, MouseButton.Left);
        Layout();
    }

    internal async Task ClickAsync(IAsyncRelayCommand command)
    {
        Click(Button(command));
        await (command.ExecutionTask ?? throw new InvalidOperationException("The control did not run its command."));
        Layout();
    }

    internal bool ShowsText(string text)
    {
        return Window.GetVisualDescendants().OfType<TextBlock>()
            .Any(block => block.IsEffectivelyVisible && block.Text == text);
    }

    internal bool ShowsView<T>() where T : UserControl
    {
        return Window.GetVisualDescendants().OfType<T>().Any(view => view.IsEffectivelyVisible);
    }

    internal void Layout()
    {
        Dispatcher.UIThread.RunJobs();
        Window.UpdateLayout();
    }

    public void Dispose()
    {
        Navigation.PageChanged -= OnPageChanged;
        _activePage?.OnNavigatedFrom();
        Window.Close();
        Lobby.Dispose();
        Social.Dispose();
        _notifications.Dispose();
        _subscription.Dispose();
        _connection.Dispose();
    }

    private void OnPageChanged(object? sender, NavigationPage page)
    {
        _activePage?.OnNavigatedFrom();
        Window.Content = _pages[page];
        _activePage = (INavigationAware)_pages[page];
        _activePage.OnNavigatedTo();
    }
}

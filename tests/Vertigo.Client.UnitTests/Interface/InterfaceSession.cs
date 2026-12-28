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
using Vertigo.Client.UI.Utilities.Audio;
using Vertigo.Client.UI.Utilities.Sessions.Services;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Utilities.Settings.Models;
using Vertigo.Client.UI.Utilities.Settings.Services;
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
    private readonly Fixture _connection;
    private readonly SocialNotificationSubscription _subscription;
    private readonly HomeNotificationsViewModel _notifications;
    private readonly Dictionary<NavigationPage, ViewModelBase> _pages;
    private INavigationAware? _activePage;

    internal InterfaceSession(string language, IUserSettingsStore? store = null, bool shareMatch = false)
        : this(new Fixture(("127.0.0.1", "20205")), (language, store), shareMatch)
    {
    }

    internal InterfaceSession(IUserSettingsStore store, string port)
        : this(new Fixture(("127.0.0.1", port)), (null, store), shareMatch: false)
    {
    }

    private InterfaceSession(Fixture connection, (string? Language, IUserSettingsStore? Store) preferences,
        bool shareMatch)
    {
        _connection = connection;
        (string? language, IUserSettingsStore? store) = preferences;
        if (language is null)
        {
            UiLanguage.Apply((store ?? _connection.Settings).Load().Language);
        }

        Text = language is null ? new TextLocalizer() : new TextLocalizer(() => CultureInfo.GetCultureInfo(language));
        ClientErrorText errors = new(Text);
        SessionGuard guard = new(_connection.Session, Navigation, _connection.ChannelCleaner);
        UiNavigationContext ui = new(Navigation, new UiServices(errors, Text, guard));
        Match = new MatchViewModel(new MatchBoardContext(LobbyClient, _connection.Session, ui)
        {
            PlaySound = PlayedSounds.Add
        }, Chat);
        Ranking = new RankingViewModel(Statistics, _connection.Session, ui);
        Settings = new SettingsViewModel(Navigation, store ?? _connection.Settings, Text)
        {
            Connection = _connection.View, AudioChanged = AppliedAudio.Add
        };
        Settings.FullScreenChanged += enabled => Window.WindowState = enabled ? WindowState.FullScreen
            : WindowState.Normal;
        SocialNavigationContext navigation = new(_connection.Session, ui);
        Access = new AccessViewModel(new AccessContext(Sessions, ui, _connection.Session), Accounts, _connection.View)
        {
            Settings = Settings
        };
        Settings.LanguageChanged += Access.RefreshAccessLanguage;
        var services = SocialServices;
        SocialOperation operation = new(_connection.Session, guard, errors);
        _subscription = new SocialNotificationSubscription(_connection.Session, services)
        {
            PlaySound = PlayedSounds.Add
        };
        _notifications = new HomeNotificationsViewModel(_subscription,
            new PendingSocialNotifications(services, services, operation), navigation);
        Lobby = new LobbyViewModel(LobbyClient, Chat, new LobbyContext(_connection.Session, ui,
            shareMatch ? Match : new MatchViewModel(Text)));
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
            [NavigationPage.Social] = Social,
            [NavigationPage.Match] = Match,
            [NavigationPage.Settings] = Settings,
            [NavigationPage.Ranking] = Ranking,
            [NavigationPage.Profile] =
                new ProfileViewModel(new ProfileSession(_connection.Session, Statistics, Statistics), ui)
        };
        Navigation.PageChanged += OnPageChanged;
    }

    internal Navigator Navigation { get; } = new();
    internal AccessStub Sessions { get; } = new();
    internal AccountStub Accounts { get; } = new();
    internal AccessViewModel Access { get; }
    internal HomeViewModel Home => (HomeViewModel)_pages[NavigationPage.Home];
    internal SettingsViewModel Settings { get; }
    internal List<AudioPreferences> AppliedAudio { get; } = [];
    internal PlayViewModel Play { get; }
    internal LobbyViewModel Lobby { get; }
    internal MatchViewModel Match { get; }
    internal RankingViewModel Ranking { get; }
    internal List<AudioCue> PlayedSounds { get; } = [];
    internal long? SessionGeneration => _connection.Session.Generation;
    internal Social.HomeNotificationsTests.ServicesStub SocialServices { get; } = new();
    internal Validation.CommunityViewModelTests.ClientStub Statistics { get; } = new();
    internal SocialViewModel Social { get; }
    internal FakeLobbyClient LobbyClient { get; } = new();
    internal FakeChatClient Chat { get; } = new();
    internal TextLocalizer Text { get; }
    internal ProbeStub ConnectionProbe => _connection.Probe;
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

    internal MainViewModel CreateMainViewModel()
    {
        Navigation.PageChanged -= OnPageChanged;
        Settings.LanguageChanged -= Access.RefreshAccessLanguage;
        MainScreensContext screens = new()
        {
            Lobby = Lobby,
            Profile = (ProfileViewModel)_pages[NavigationPage.Profile],
            Ranking = Ranking,
            Settings = Settings
        };
        MainSocialContext social = new(_connection.Session, Social);
        return new MainViewModel(Navigation, Access, new MainContext(Home, social, screens));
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
        Settings.LanguageChanged -= Access.RefreshAccessLanguage;
        LeaveActivePage();
        Window.Close();
        Lobby.Dispose();
        Social.Dispose();
        _notifications.Dispose();
        _subscription.Dispose();
        _connection.Dispose();
    }

    private void OnPageChanged(object? sender, NavigationPage page)
    {
        LeaveActivePage();
        Window.Content = _pages[page];
        _activePage = (INavigationAware)_pages[page];
        _activePage.OnNavigatedTo();
    }

    private void LeaveActivePage()
    {
        if (_activePage == Access)
        {
            Settings.SavePendingAudio();
        }

        _activePage?.OnNavigatedFrom();
    }
}

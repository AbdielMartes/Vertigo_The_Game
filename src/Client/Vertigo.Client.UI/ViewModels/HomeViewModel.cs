using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.UI.Resources;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Client.UI.ViewModels.Social;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class HomeViewModel : ViewModelBase, INavigationAware
{
    private static readonly string[] GlossaryTopics =
    [
        "Modules", "CentralTowers", "PersonalTower", "Dismantle", "MasterPlan",
        "Recycle", "Inversion", "IndividualBlock", "GlobalBlock"
    ];

    private readonly ISessionCoordinator _sessions;
    private readonly PlayerSession _playerSession;
    private readonly INavigator _navigation;
    private readonly IClientErrorText _errors;
    private readonly ISessionGuard _coordinator;
    private readonly ITextLocalizer _text;
    private readonly SocialViewModel _social;
    private string _errorMessage = string.Empty;
    private bool _isBusy;

    public PlayViewModel Play { get; }
    public IRelayCommand OpenPlayCommand { get; }

    public IAsyncRelayCommand LogoutCommand { get; }
    public IRelayCommand OpenSocialCommand { get; }
    public IRelayCommand<HomeNotification> OpenNotificationCommand { get; }
    public HomeNotificationsViewModel Notifications { get; }
    public IRelayCommand OpenProfileCommand { get; }
    public IRelayCommand OpenRankingCommand { get; }
    public IRelayCommand OpenSettingsCommand { get; }

    public string Username => _playerSession.Username ?? string.Empty;
    public IImage? Avatar => AvatarCatalog.Resolve(_playerSession.AvatarId);
    public bool IsGuest => _playerSession.IsGuest;

    public string ErrorMessage
    {
        get
        {
            return _errorMessage;
        }
        private set
        {
            SetProperty(ref _errorMessage, value);
        }
    }

    public bool IsBusy
    {
        get
        {
            return _isBusy;
        }
        private set
        {
            SetProperty(ref _isBusy, value);
        }
    }

    public bool CanUseSocial => !IsGuest;
    public string RequestText => _text.Get("Home.NotificationFriendRequest");
    public string InviteText => _text.Get("Home.NotificationLobbyInvitation");
    public string BrandText => _text.Get("Access.Brand");
    public string? SocialTooltipText => IsGuest ? RegisteredOnlyText : null;
    public string RegisteredOnlyText => _text.Get("Social.RegisteredOnly");

    public string PlayerTag => string.IsNullOrEmpty(Username) ? string.Empty : "@" + Username;
    public string AccountKindText => _text.Get(IsGuest ? "Home.GuestAccount" : "Home.RegisteredAccount");
    public string BrandSubtitle => _text.Get("Home.BrandSubtitle");
    public string PlayText => _text.Get("Home.Play");
    public string SocialText => _text.Get("Home.Social");
    public string RankingText => _text.Get("Home.Ranking");
    public string SettingsText => _text.Get("Home.Settings");
    public string ProfileText => _text.Get("Home.Profile");
    public IEnumerable<HomeGlossaryEntry> GlossaryEntries => GlossaryTopics.Select(key => new HomeGlossaryEntry(
        _text.Get($"Home.Glossary.{key}.Term"), _text.Get($"Home.Glossary.{key}.Description")));

    public string GlossaryText => _text.Get("Home.Glossary");
    public string LogoutText => _text.Get("Home.Logout");

    public HomeViewModel(HomeContext context, PlayViewModel play,
        HomeNotificationsViewModel notifications)
    {
        _sessions = context.Sessions;
        _playerSession = context.NavigationContext.Session;
        _navigation = context.NavigationContext.Ui.Navigation;
        Play = play;
        _errors = context.NavigationContext.Ui.Services.Errors;
        _coordinator = context.NavigationContext.Ui.Services.SessionGuard;
        _text = context.NavigationContext.Ui.Services.Text;
        LogoutCommand = new AsyncRelayCommand(LogoutAsync);
        OpenSocialCommand = new RelayCommand(OpenSocial);
        OpenPlayCommand = new RelayCommand(OpenPlay);
        _social = context.Social;
        Notifications = notifications;
        OpenNotificationCommand = new RelayCommand<HomeNotification>(OpenNotification);
        OpenProfileCommand = new RelayCommand(OpenProfile);
        OpenRankingCommand = new RelayCommand(OpenRanking);
        OpenSettingsCommand = new RelayCommand(OpenSettings);
    }


    public void OnNavigatedTo()
    {
        IsBusy = false;
        ErrorMessage = string.Empty;
        if (_coordinator.HasActiveSession())
        {
            RefreshIdentity();
            NotifyLanguageChanged();
            _ = Notifications.ActivateAsync();
        }
    }

    public void OnNavigatedFrom()
    {
        ErrorMessage = string.Empty;
        Notifications.Deactivate();
    }

    public void RefreshIdentity()
    {
        OnPropertyChanged(nameof(Username));
        OnPropertyChanged(nameof(Avatar));
        OnPropertyChanged(nameof(IsGuest));
        OnPropertyChanged(nameof(CanUseSocial));
        OnPropertyChanged(nameof(PlayerTag));
        OnPropertyChanged(nameof(AccountKindText));
    }

    private void OpenPlay()
    {
        if (!IsBusy && _coordinator.HasActiveSession())
        {
            _navigation.NavigateTo(NavigationPage.Play);
        }
    }

    private void OpenNotification(HomeNotification? item)
    {
        if (!IsBusy && item is not null && Notifications.Items.Contains(item)
            && _playerSession.RegisteredGeneration.HasValue)
        {
            _social.OpenNotifications(item.IsInvitation);
        }
    }

    private void OpenProfile()
    {
        if (!IsBusy && _coordinator.HasActiveSession())
        {
            _navigation.NavigateTo(NavigationPage.Profile);
        }
    }

    private void OpenRanking()
    {
        if (!IsBusy && _coordinator.HasActiveSession())
        {
            _navigation.NavigateTo(NavigationPage.Ranking);
        }
    }

    private void OpenSettings()
    {
        if (!IsBusy && _coordinator.HasActiveSession())
        {
            _navigation.NavigateTo(NavigationPage.Settings);
        }
    }

    private void NotifyLanguageChanged()
    {
        OnPropertyChanged(nameof(AccountKindText));
        OnPropertyChanged(nameof(BrandText));
        OnPropertyChanged(nameof(RegisteredOnlyText));
        OnPropertyChanged(nameof(SocialTooltipText));
        OnPropertyChanged(nameof(RequestText));
        OnPropertyChanged(nameof(InviteText));
        OnPropertyChanged(nameof(BrandSubtitle));
        OnPropertyChanged(nameof(PlayText));
        OnPropertyChanged(nameof(SocialText));
        OnPropertyChanged(nameof(RankingText));
        OnPropertyChanged(nameof(SettingsText));
        OnPropertyChanged(nameof(ProfileText));
        OnPropertyChanged(nameof(LogoutText));
        OnPropertyChanged(nameof(GlossaryText));
        OnPropertyChanged(nameof(GlossaryEntries));
    }

    private void OpenSocial()
    {
        long? session = _playerSession.Generation;
        if (session is null)
        {
            _coordinator.Invalidate();
        }
        else if (_playerSession.IsGuest)
        {
            ErrorMessage = _text.Get("Social.RegisteredOnly");
        }
        else
        {
            _navigation.NavigateTo(NavigationPage.Social);
        }
    }

    private async Task LogoutAsync()
    {
        if (!IsBusy && !Play.HasActiveLobby && _coordinator.HasActiveSession()
            && _playerSession.Generation is long session)
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                ClientResult<bool> result = await Task.Run(() => _sessions.Logout(session));
                ApplyLogoutResult(result, session);
            }
            catch (Exception ex)
            {
                ClientDiagnostics.Log.RecordUnexpectedFailure(nameof(LogoutAsync), ex);
                if (_playerSession.IsCurrent(session) || _playerSession.HasEnded(session))
                {
                    _coordinator.Invalidate(session, "Access.RemoteLogoutUnconfirmed");
                }
            }
            finally
            {
                if (_playerSession.IsCurrent(session))
                {
                    IsBusy = false;
                }
            }
        }
    }

    private void ApplyLogoutResult(ClientResult<bool> result, long session)
    {
        if (_playerSession.IsCurrent(session) || _playerSession.HasEnded(session))
        {
            bool isConfirmed = _errors.IsUnauthorized(result) || (result.IsSuccess && result.Value);
            _coordinator.Invalidate(session, isConfirmed ? null : "Access.RemoteLogoutUnconfirmed");
        }
    }

}

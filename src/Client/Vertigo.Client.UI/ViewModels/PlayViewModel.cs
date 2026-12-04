using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.ServiceModel;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class PlayViewModel : ViewModelBase, INavigationAware
{
    private const int DefaultCapacity = 4;

    private readonly INavigator _navigation;
    private readonly ISessionGuard _guard;
    private readonly PlayerSession _session;
    private readonly LobbyViewModel _lobby;
    private readonly ILobbyClient _lobbies;
    private readonly ITextLocalizer _text;
    private readonly IClientErrorText _errors;
    private bool _isBusy;
    private bool _isPublic = true;
    private int _maxPlayers = DefaultCapacity;
    private string _lobbyCode = string.Empty;
    private string _errorMessage = string.Empty;
    private string _codeError = string.Empty;
    private int _generation;
    private string _existingLobbyCode = string.Empty;
    private bool _isCheckingMembership;

    public PagedDirectory<LobbySummary, PublicLobbiesCursor> PublicLobbiesPage { get; }
    public static IReadOnlyList<int> Capacities { get; } = Array.AsReadOnly(new[] { 2, 3, 4, 5, 6 });
    public IAsyncRelayCommand ResumeLobbyCommand { get; }
    public IRelayCommand BackCommand { get; }
    public IRelayCommand PublicRoomCommand { get; }
    public IRelayCommand PrivateRoomCommand { get; }
    public IAsyncRelayCommand CreateCommand { get; }
    public IAsyncRelayCommand JoinCodeCommand { get; }
    public IAsyncRelayCommand RefreshPublicCommand { get; }
    public IAsyncRelayCommand<LobbySummary> JoinPublicCommand { get; }
    public ObservableCollection<LobbySummary> PublicLobbies => PublicLobbiesPage.Items;
    public string LoadMoreText => _text.Get("Directory.LoadMore");
    public bool IsPublicListEmpty => !PublicLobbiesPage.IsLoading && PublicLobbies.Count == 0
        && string.IsNullOrEmpty(PublicLobbiesPage.Error);
    public string ExistingLobbyCode
    {
        get
        {
            return _existingLobbyCode;
        }
        private set
        {
            if (SetProperty(ref _existingLobbyCode, value))
            {
                OnPropertyChanged(nameof(HasExistingLobby));
            }
        }
    }
    public bool HasExistingLobby => !string.IsNullOrWhiteSpace(ExistingLobbyCode);
    public string ResumeLobbyText => _text.Get("Play.ResumeLobby");

    public bool IsPublic
    {
        get
        {
            return _isPublic;
        }
        set
        {
            if (SetProperty(ref _isPublic, value))
            {
                OnPropertyChanged(nameof(IsPrivate));
            }
        }
    }

    public bool IsPrivate => !IsPublic;

    public bool CanCreateLobby => _session.RegisteredGeneration.HasValue;
    public bool ShowCreationNotice => _session.IsGuest;

    public int MaxPlayers
    {
        get
        {
            return _maxPlayers;
        }
        set
        {
            SetProperty(ref _maxPlayers, value);
        }
    }

    public string LobbyCode
    {
        get
        {
            return _lobbyCode;
        }
        set
        {
            if (SetProperty(ref _lobbyCode, value ?? string.Empty))
            {
                CodeError = string.Empty;
            }
        }
    }

    public string CodeError
    {
        get
        {
            return _codeError;
        }
        private set
        {
            SetProperty(ref _codeError, value);
        }
    }

    public string ErrorMessage
    {
        get
        {
            return _errorMessage;
        }
        private set
        {
            if (SetProperty(ref _errorMessage, value))
            {
                OnPropertyChanged(nameof(HasError));
            }
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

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

    public string TitleText => _text.Get("Play.Title");
    public string CreateTitleText => _text.Get("Play.CreateTitle");
    public string CreationNotice => _text.Get(ServiceMessageKeys.LobbyRegisteredHostRequired);
    public string PublicText => _text.Get("Play.Public");
    public string PrivateText => _text.Get("Play.Private");
    public string MaxPlayersText => _text.Get("Play.MaxPlayers");

    public string CreateText => _text.Get("Play.Create");
    public string JoinTitleText => _text.Get("Play.JoinTitle");
    public string CodeText => _text.Get("Play.Code");
    public string JoinText => _text.Get("Play.Join");
    public string BrowseTitleText => _text.Get("Play.BrowseTitle");
    public string RefreshText => _text.Get("Play.Refresh");
    public string EmptyText => _text.Get("Play.Empty");
    public string BackText => _text.Get("Navigation.Back");

    internal bool HasActiveLobby => !string.IsNullOrEmpty(_lobby.LobbyCode);

    public PlayViewModel(SocialNavigationContext context, LobbyViewModel lobby, ILobbyClient lobbies)
    {
        _navigation = context.Ui.Navigation;
        _guard = context.Ui.Services.SessionGuard;
        _session = context.Session;
        _text = context.Ui.Services.Text;
        _errors = context.Ui.Services.Errors;
        _lobby = lobby;
        _lobbies = lobbies;
        SocialOperation operation = new(_session, _guard, _errors);
        PublicLobbiesPage = new(new(
            page => ClientResult<DirectoryPage<LobbySummary, PublicLobbiesCursor>>.Success(
                _lobbies.GetPublicLobbiesPage(DirectoryPageItems.Request(page.Cursor), page.Token)),
            row => row.CurrentPlayers < row.MaxPlayers && !string.IsNullOrWhiteSpace(row.HostUsername)
                ? DirectoryPageItems.Lobby(row.LobbyCode, row.CurrentPlayers, row.MaxPlayers) : null,
            (cursor, room, _) => cursor.LobbyCode == room.LobbyCode && cursor.CreatedAtUtc != default
                && cursor.CreatedAtUtc.Offset == TimeSpan.Zero),
            operation, "Play.NetworkError");
        PublicLobbiesPage.PropertyChanged += (_, _) => OnPropertyChanged(nameof(IsPublicListEmpty));
        PublicLobbies.CollectionChanged += (_, _) => OnPropertyChanged(nameof(IsPublicListEmpty));
        BackCommand = new RelayCommand(Back);
        PublicRoomCommand = new RelayCommand(() => IsPublic = true);
        PrivateRoomCommand = new RelayCommand(() => IsPublic = false);
        CreateCommand = new AsyncRelayCommand(CreateAsync, () => CanCreateLobby);
        JoinCodeCommand = new AsyncRelayCommand(JoinCodeAsync);
        RefreshPublicCommand = new AsyncRelayCommand(RefreshPublicAsync);
        JoinPublicCommand = new AsyncRelayCommand<LobbySummary>(JoinPublicAsync);
        ResumeLobbyCommand = new AsyncRelayCommand(ResumeLobbyAsync);
    }

    public void OnNavigatedTo()
    {
        _generation++;
        _isCheckingMembership = false;
        ErrorMessage = _lobby.ConsumeWaitingRoomClosure() ? _text.Get("Lobby.WaitingRoomClosed") : string.Empty;
        IsBusy = false;
        OnPropertyChanged(nameof(CanCreateLobby));
        OnPropertyChanged(nameof(ShowCreationNotice));
        CreateCommand.NotifyCanExecuteChanged();
        RefreshLanguage();
        _ = CheckMembershipAsync();
        _ = RefreshPublicAsync();
    }

    public void OnNavigatedFrom()
    {
        _generation++;
        _isCheckingMembership = false;
        ExistingLobbyCode = string.Empty;
        ErrorMessage = string.Empty;
        CodeError = string.Empty;
        PublicLobbiesPage.Reset();
        OnPropertyChanged(nameof(IsPublicListEmpty));
    }

    private void Back()
    {
        if (!IsBusy)
        {
            _navigation.NavigateTo(NavigationPage.Home);
        }
    }

    private bool IsCurrent(long? original, int generation)
    {
        return original is not null
            && _session.IsCurrent(original.Value)
            && _generation == generation
            && _navigation.CurrentPage == NavigationPage.Play;
    }

    private async Task CreateAsync()
    {
        if (!_guard.HasActiveSession() || _session.RegisteredGeneration is not long current)
        {
            return;
        }

        if (HasExistingLobby)
        {
            ErrorMessage = _text.Get("Lobby.PlayerAlreadyInLobby");
            return;
        }

        int generation = _generation;
        if (!IsBusy)
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                await CreateLobbyForSessionAsync(current, generation);
            }
            catch (Exception ex)
            {
                if (IsCurrent(current, generation))
                {
                    ErrorMessage = _errors.FromException(ex, "Play.NetworkError");
                }
            }
            finally
            {
                if (_generation == generation)
                {
                    IsBusy = false;
                }
            }
        }
    }

    private async Task CreateLobbyForSessionAsync(long current, int generation)
    {
        if (!Capacities.Contains(MaxPlayers))
        {
            ErrorMessage = _text.Get("Play.InvalidCapacity");
        }
        else
        {
            bool success = await _lobby.CreateAsync((IsPublic, MaxPlayers), current, () => IsCurrent(current,
                generation));
            if (IsCurrent(current, generation) && !success)
            {
                ErrorMessage = _lobby.ErrorMessage;
                await CheckMembershipAsync();
            }
        }
    }

    private async Task CheckMembershipAsync()
    {
        long? session = _session.Generation;
        int generation = _generation;
        if (_isCheckingMembership || !_guard.HasActiveSession() || session is null)
        {
            return;
        }

        _isCheckingMembership = true;
        try
        {
            LobbyPreparation? current = await Task.Run(() => _session.RunWithToken(session,
                    token => _lobbies.GetCurrentLobby(token)));
            if (IsCurrent(session, generation))
            {
                ExistingLobbyCode = current?.LobbyCode ?? string.Empty;
            }
        }
        catch (Exception ex)
        {
            if (IsCurrent(session, generation))
            {
                ExistingLobbyCode = string.Empty;
                if (IsUnexpectedMembershipFailure(ex))
                {
                    ErrorMessage = _errors.FromException(ex, "Error.Unknown");
                }
            }
        }
        finally
        {
            if (generation == _generation)
            {
                _isCheckingMembership = false;
            }
        }
    }

    private static bool IsUnexpectedMembershipFailure(Exception exception)
    {
        bool unexpected;
        if (exception is FaultException<ServiceFault> fault)
        {
            unexpected = fault.Detail?.ErrorCode == ServiceErrorCodes.Unexpected;
        }
        else
        {
            unexpected = CommunicationFailureClassifier.Classify(exception) == FailureKind.Unexpected;
        }

        return unexpected;
    }

    private async Task ResumeLobbyAsync()
    {
        string code = ExistingLobbyCode;
        if (!IsBusy && LobbyCodeRules.TryNormalize(code, out string normalized))
        {
            await JoinAsync(normalized);
        }
    }

    private async Task JoinCodeAsync()
    {
        if (LobbyCodeRules.TryNormalize(LobbyCode, out string normalized))
        {
            await JoinAsync(normalized);
        }
        else
        {
            int length = LobbyCode.Trim().Length;
            CodeError = _text.Get(length == LobbyCodeRules.Length ? "Play.CodeAlphabet" : "Play.CodeLength");
        }
    }

    private async Task JoinPublicAsync(LobbySummary? selected)
    {
        if (selected is not null && PublicLobbies.Contains(selected)
            && LobbyCodeRules.TryNormalize(selected.LobbyCode, out string code))
        {
            await JoinAsync(code);
        }
    }

    private async Task JoinAsync(string code)
    {
        long? current = _session.Generation;
        int generation = _generation;
        if (!IsBusy && _guard.HasActiveSession() && current is not null)
        {
            IsBusy = true;
            ErrorMessage = string.Empty;
            try
            {
                bool success = await _lobby.JoinAsync(code, current, () => IsCurrent(current, generation));
                if (IsCurrent(current, generation) && !success)
                {
                    await RecoverFromJoinRejectionAsync(current.Value);
                }
            }
            catch (Exception ex)
            {
                if (IsCurrent(current, generation))
                {
                    ErrorMessage = _errors.FromException(ex, "Play.NetworkError");
                }
            }
            finally
            {
                if (_generation == generation)
                {
                    IsBusy = false;
                }
            }
        }
    }

    private async Task RecoverFromJoinRejectionAsync(long session)
    {
        ErrorMessage = _lobby.ErrorMessage;
        switch (_lobby.LastJoinErrorCode)
        {
            case ServiceErrorCodes.LobbyNotFound:
            case ServiceErrorCodes.LobbyFull:
            case ServiceErrorCodes.LobbyAlreadyStarted:
            case ServiceErrorCodes.LobbyAlreadyInGame:
                await PublicLobbiesPage.RefreshAsync(session);
                break;
            case ServiceErrorCodes.PlayerAlreadyInLobby:
                await CheckMembershipAsync();
                break;
        }
    }

    private async Task RefreshPublicAsync()
    {
        if (!IsBusy && _guard.HasActiveSession() && _session.Generation is { } session)
        {
            await PublicLobbiesPage.RefreshAsync(session);
        }
    }

    private void RefreshLanguage()
    {
        OnPropertyChanged(nameof(TitleText));
        OnPropertyChanged(nameof(LoadMoreText));
        OnPropertyChanged(nameof(CreateTitleText));
        OnPropertyChanged(nameof(CreationNotice));
        OnPropertyChanged(nameof(PublicText));
        OnPropertyChanged(nameof(PrivateText));
        OnPropertyChanged(nameof(MaxPlayersText));

        OnPropertyChanged(nameof(CreateText));
        OnPropertyChanged(nameof(JoinTitleText));
        OnPropertyChanged(nameof(CodeText));
        OnPropertyChanged(nameof(JoinText));
        OnPropertyChanged(nameof(BrowseTitleText));
        OnPropertyChanged(nameof(RefreshText));
        OnPropertyChanged(nameof(EmptyText));
        OnPropertyChanged(nameof(BackText));
        OnPropertyChanged(nameof(ResumeLobbyText));
    }
}

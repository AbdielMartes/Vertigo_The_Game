using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed partial class FriendsViewModel : SocialViewModelBase
{
    private readonly IFriendshipClient _client;
    private string _searchTerm = string.Empty;
    private Guid _selectedPlayerId;
    private Guid _selectedSearchPlayerId;
    private Guid _pendingSenderId;
    private long _pageGeneration;
    private long _searchRevision;
    private string _requestError = string.Empty;
    private string _searchError = string.Empty;
    private bool _hasSearch;
    private bool _isSearching;

    public PagedDirectory<FriendEntry, PlayerDirectoryCursor> FriendsPage { get; }
    public ObservableCollection<PlayerSearchEntry> SearchResults { get; } = new();
    public PagedDirectory<FriendshipInvitationEntry, PlayerDirectoryCursor> RequestsPage { get; }
    public IAsyncRelayCommand ReloadFriendsCommand { get; }
    public IAsyncRelayCommand ReloadRequestsCommand { get; }
    public IAsyncRelayCommand RefreshCommand { get; }
    public IAsyncRelayCommand SearchCommand { get; }
    public IAsyncRelayCommand SendRequestCommand { get; }
    public IAsyncRelayCommand AcceptCommand { get; }
    public IAsyncRelayCommand RejectCommand { get; }
    public IAsyncRelayCommand RemoveCommand { get; }
    public ObservableCollection<FriendEntry> Friends => FriendsPage.Items;
    public IReadOnlyList<FriendEntry> FriendsByPresence => Friends.OrderByDescending(friend => friend.IsOnline == true)
        .ToArray();
    public string OnlineText => Text.Get("Friends.Online");
    public string OfflineText => Text.Get("Friends.Offline");
    public ObservableCollection<FriendshipInvitationEntry> PendingRequests => RequestsPage.Items;
    public string SearchTerm
    {
        get
        {
            return _searchTerm;
        }
        set
        {
            if (SetProperty(ref _searchTerm, value))
            {
                InvalidateSearch();
            }
        }
    }

    public string RequestError
    {
        get
        {
            return _requestError;
        }
        private set
        {
            SetProperty(ref _requestError, value);
        }
    }

    public string SearchError
    {
        get
        {
            return _searchError;
        }
        private set
        {
            if (SetProperty(ref _searchError, value))
            {
                NotifySearch();
            }
        }
    }

    public bool HasSearchResults => SearchResults.Count > 0;
    public bool IsSearching => _isSearching;
    public string SearchStatus
    {
        get
        {
            string status = string.Empty;
            if (IsSearching)
            {
                status = Text.Get("SocialUi.Searching");
            }
            else if (_hasSearch && !HasSearchResults)
            {
                status = Text.Get("SocialUi.NoResults");
            }

            return status;
        }
    }

    public string SelectedRelationText => SearchResults.FirstOrDefault(row => row.PlayerId == SelectedSearchPlayerId)
        is { } item ? DescribeRelation(item) : string.Empty;

    public bool CanSendRequest => !IsBusy
        && SearchResults.FirstOrDefault(item => item.PlayerId == SelectedSearchPlayerId)
            is { Relation: PlayerRelation.None } row && !PendingRequests.Any(request => request.SenderId
                == row.PlayerId)
        && !Friends.Any(friend => friend.PlayerId == row.PlayerId);
    public bool CanRemoveFriend => !IsBusy && SelectedPlayerId != Guid.Empty;
    public bool CanRespond => !IsBusy && PendingSenderId != Guid.Empty;
    public Guid SelectedSearchPlayerId
    {
        get
        {
            return _selectedSearchPlayerId;
        }
        set
        {
            if (SetProperty(ref _selectedSearchPlayerId, value))
            {
                NotifyActions();
            }
        }
    }

    public Guid SelectedPlayerId
    {
        get
        {
            return _selectedPlayerId;
        }
        set
        {
            if (SetProperty(ref _selectedPlayerId, value))
            {
                NotifyActions();
            }
        }
    }
    public Guid PendingSenderId
    {
        get
        {
            return _pendingSenderId;
        }
        set
        {
            if (SetProperty(ref _pendingSenderId, value))
            {
                NotifyActions();
            }
        }
    }

    public FriendsViewModel(IFriendshipClient client, SocialOperation operation, ITextLocalizer text)
        : base(operation, text)
    {
        _client = client;
        FriendsPage = new(new(
            page => _client.GetFriendsPage(DirectoryPageItems.Request(page.Cursor), page.Token),
            friend => DirectoryPageItems.Player(friend.Username, friend.PlayerId),
            (cursor, friend, _) => DirectoryPageItems.IsMatchingPlayer(cursor, PlayerDirectoryKind.Friends,
                (friend.Username, friend.PlayerId, null))), operation, "Social.FriendsFailed");
        RequestsPage = new(new(
            page => _client.GetPendingFriendRequestsPage(DirectoryPageItems.Request(page.Cursor), page.Token),
            request => DirectoryPageItems.Player(request.SenderUsername, request.SenderId),
            (cursor, request, _) => DirectoryPageItems.IsMatchingPlayer(cursor, PlayerDirectoryKind.PendingRequests,
                (request.SenderUsername, request.SenderId, null))), operation, "Social.FriendsFailed");
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        SearchCommand = new AsyncRelayCommand(SearchAsync, AsyncRelayCommandOptions.AllowConcurrentExecutions);
        ReloadFriendsCommand = new AsyncRelayCommand(RefreshFriendsAsync);
        ReloadRequestsCommand = new AsyncRelayCommand(RefreshRequestsAsync);
        SendRequestCommand = new AsyncRelayCommand(SendRequestAsync);
        AcceptCommand = new AsyncRelayCommand(() => RespondAsync(true));
        RejectCommand = new AsyncRelayCommand(() => RespondAsync(false));
        RemoveCommand = new AsyncRelayCommand(RemoveAsync);
        PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(IsBusy))
            {
                NotifyActions();
            }
        };
        FriendsPage.PageApplied += (_, _) => OnPropertyChanged(nameof(FriendsByPresence));
        Friends.CollectionChanged += HandleFriendsCollectionChanged;
        PendingRequests.CollectionChanged += (_, _) => NotifyActions();
        SearchResults.CollectionChanged += (_, _) => NotifySearch();
    }

    public Task RefreshAsync()
    {
        return Operation.GetRegisteredGeneration() is { } session
            ? Task.WhenAll(FriendsPage.RefreshAsync(session), RequestsPage.RefreshAsync(session))
            : Task.CompletedTask;
    }

    internal Task RefreshRequestsAsync()
    {
        return Operation.GetRegisteredGeneration() is { } session
            ? RequestsPage.RefreshAsync(session) : Task.CompletedTask;
    }

    internal void ResetPages()
    {
        ResetMutation();
        _pageGeneration++;
        InvalidateSearch();
        RequestError = string.Empty;
        ClearError();
        FriendsPage.Reset();
        RequestsPage.Reset();
    }

    internal void ClearRequestError()
    {
        if (!IsBusy)
        {
            RequestError = string.Empty;
        }
    }

    public void Reset()
    {
        ResetPages();
        SearchResults.Clear();
        SelectedPlayerId = Guid.Empty;
        SelectedSearchPlayerId = Guid.Empty;
        PendingSenderId = Guid.Empty;
        SearchTerm = string.Empty; ClearError();
    }

    private Task RefreshFriendsAsync()
    {
        return Operation.GetRegisteredGeneration() is { } session
            ? FriendsPage.RefreshAsync(session) : Task.CompletedTask;
    }

    private Task SearchAsync()
    {
        return IsSearching ? Task.CompletedTask : ReadSearchAsync();
    }

    private async Task ReadSearchAsync()
    {
        string query = SearchTerm.Trim();
        InvalidateSearch();
        long revision = _searchRevision;
        if (query.Length < 3)
        {
            SearchError = Text.Get("Social.SearchLength");
        }
        else if (Operation.GetRegisteredGeneration() is { } session)
        {
            _isSearching = true;
            NotifySearch();
            try
            {
                ClientResult<List<PlayerSearchEntry>>? result = await Operation.RunAsync(session, token => _client
                    .SearchPlayers(query, token));
                if (revision == _searchRevision && Operation.Check(result, session))
                {
                    ApplySearch(result);
                }
            }
            catch (Exception ex)
            {
                SocialOperation.RecordUnexpected(ex, nameof(ReadSearchAsync));
                if (revision == _searchRevision && Operation.IsCurrent(session))
                {
                    SearchError = Text.Get("Social.SearchFailed");
                }
            }
            finally
            {
                if (revision == _searchRevision)
                {
                    _isSearching = false;
                    NotifySearch();
                }
            }
        }
    }

    private void ApplySearch(ClientResult<List<PlayerSearchEntry>> result)
    {
        if (!result.IsSuccess || result.Value is null)
        {
            SearchError = Operation.Error(result, "Social.SearchFailed");
        }
        else
        {
            _hasSearch = true;
            foreach (PlayerSearchEntry player in result.Value)
            {
                SearchResults.Add(player);
            }
        }
    }

    private void InvalidateSearch()
    {
        _searchRevision++;
        _hasSearch = false;
        _isSearching = false;
        SearchResults.Clear();
        SearchError = string.Empty;
        NotifySearch();
    }

    private void NotifySearch()
    {
        OnPropertyChanged(nameof(HasSearchResults));
        OnPropertyChanged(nameof(IsSearching));
        OnPropertyChanged(nameof(SearchStatus));
        NotifyActions();
    }

    private void HandleFriendsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs eventArgs)
    {
        NotifyActions();
        if (eventArgs.Action == NotifyCollectionChangedAction.Reset)
        {
            OnPropertyChanged(nameof(FriendsByPresence));
        }
    }

    private void NotifyActions()
    {
        OnPropertyChanged(nameof(CanSendRequest));
        OnPropertyChanged(nameof(CanRemoveFriend));
        OnPropertyChanged(nameof(CanRespond));
        OnPropertyChanged(nameof(SelectedRelationText));
    }

    private string DescribeRelation(PlayerSearchEntry player)
    {
        string key = player.Relation switch
        {
            PlayerRelation.Friends => "Friends.AlreadyFriends",
            PlayerRelation.RequestSent => "SocialUi.RequestAlreadySent",
            PlayerRelation.Blocked => "SocialUi.ActionUnavailable",
            _ when Friends.Any(friend => friend.PlayerId == player.PlayerId) => "Friends.AlreadyFriends",
            _ when PendingRequests.Any(request => request.SenderId == player.PlayerId) => "SocialUi.RequestPending",
            _ => string.Empty
        };
        return key.Length == 0 ? string.Empty : Text.Get(key);
    }

    private async Task SendRequestAsync()
    {
        if (CanSendRequest && Operation.GetRegisteredGeneration() is { } session)
        {
            Guid targetPlayerId = SelectedSearchPlayerId;
            long navigation = _pageGeneration;
            long search = _searchRevision;
            IsBusy = true;
            ClearError();
            try
            {
                ClientResult<PlayerRelation> result = await Operation.RunAsync(session,
                    token => _client.SendFriendRequest(targetPlayerId, token));
                await ApplyFriendRequestAsync(targetPlayerId, result, (session, navigation, search));
            }
            catch (Exception ex)
            {
                SocialOperation.RecordUnexpected(ex, nameof(SendRequestAsync));
                if (navigation == _pageGeneration && search == _searchRevision && Operation.IsCurrent(session))
                {
                    ErrorMessage = Text.Get("Social.RequestFailed");
                }
            }
            finally
            {
                if (navigation == _pageGeneration)
                {
                    CompleteOperation(session);
                }
            }
        }
    }

    private async Task ApplyFriendRequestAsync(Guid target, ClientResult<PlayerRelation> result,
        (long Session, long Navigation, long Search) request)
    {
        if (Operation.Check(result, request.Session) && request.Navigation == _pageGeneration
            && request.Search == _searchRevision)
        {
            ApplyFriendRequestResult(target, result);
            if (result.HasUnconfirmedOutcome)
            {
                await ReconcileSearchResultAsync(target, request);
            }
        }
    }

    private async Task ReconcileSearchResultAsync(Guid target, (long Session, long Navigation, long Search) request)
    {
        string query = SearchTerm.Trim();
        ClientResult<List<PlayerSearchEntry>> reply = await Operation.RunAsync(request.Session,
            token => _client.SearchPlayers(query, token));
        if (request.Navigation == _pageGeneration && request.Search == _searchRevision
            && Operation.Check(reply, request.Session) && reply.IsSuccess
            && reply.Value?.FirstOrDefault(row => row.PlayerId == target) is { } current)
        {
            ApplyFriendRequestResult(target, ClientResult<PlayerRelation>.Success(current.Relation));
            if (current.Relation is PlayerRelation.RequestSent or PlayerRelation.Friends)
            {
                ClearError();
            }
        }
    }

    private void ApplyFriendRequestResult(Guid targetPlayerId, ClientResult<PlayerRelation> result)
    {
        if (result.IsSuccess)
        {
            PlayerSearchEntry? row = SearchResults.FirstOrDefault(item => item.PlayerId == targetPlayerId);
            if (row is not null)
            {
                row.Relation = result.Value;
                NotifyActions();
            }
        }
        else
        {
            ErrorMessage = Operation.Error(result, "Social.RequestFailed");
        }
    }

    private Task RespondAsync(bool accept)
    {
        Task mutation;
        if (!IsBusy && PendingRequests.Any(item => item.SenderId == PendingSenderId)
            && Operation.GetRegisteredGeneration() is { } session)
        {
            Guid playerId = PendingSenderId;
            long generation = _pageGeneration;
            mutation = RunMutationAndRefreshAsync(session,
                token => _client.RespondToFriendship(playerId, accept, token),
                ("Social.RequestFailed", () => RefreshIfCurrent(generation),
                message => SetMutationError(generation, message, request: true)));
        }
        else
        {
            mutation = Task.CompletedTask;
        }

        return mutation;
    }

    private Task RemoveAsync()
    {
        Task mutation;
        if (!IsBusy && Friends.Any(item => item.PlayerId == SelectedPlayerId)
            && Operation.GetRegisteredGeneration() is { } session)
        {
            Guid playerId = SelectedPlayerId;
            long generation = _pageGeneration;
            mutation = RunMutationAndRefreshAsync(session, token => _client.RemoveFriendship(playerId, token),
                ("Social.RequestFailed", () => RefreshIfCurrent(generation),
                message => SetMutationError(generation, message, request: false)));
        }
        else
        {
            mutation = Task.CompletedTask;
        }

        return mutation;
    }

    private Task RefreshIfCurrent(long generation)
    {
        return generation == _pageGeneration ? RefreshAsync() : Task.CompletedTask;
    }

    private void SetMutationError(long generation, string message, bool request)
    {
        if (generation == _pageGeneration)
        {
            if (request)
            {
                RequestError = message;
            }
            else
            {
                ErrorMessage = message;
            }
        }
    }
}

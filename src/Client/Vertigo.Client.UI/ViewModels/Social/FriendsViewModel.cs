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

public sealed class FriendsViewModel : SocialViewModelBase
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

    public FriendsViewModel(IFriendshipClient client, SocialOperation operation, ITextLocalizer text)
        : base(operation, text)
    {
        _client = client;
        FriendsPage = new(new(
            page => _client.GetFriendsPage(DirectoryPageItems.Request(page.Cursor), page.Token),
            friend => DirectoryPageItems.Player(friend.Username, friend.PlayerId),
            (cursor, friend, _) => DirectoryPageItems.MatchesPlayer(cursor, PlayerDirectoryKind.Friends,
                (friend.Username, friend.PlayerId, null))), operation, "Social.FriendsFailed");
        RequestsPage = new(new(
            page => _client.GetPendingFriendRequestsPage(DirectoryPageItems.Request(page.Cursor), page.Token),
            request => DirectoryPageItems.Player(request.SenderUsername, request.SenderId),
            (cursor, request, _) => DirectoryPageItems.MatchesPlayer(cursor, PlayerDirectoryKind.PendingRequests,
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
        Friends.CollectionChanged += OnFriendsChanged;
        PendingRequests.CollectionChanged += (_, _) => NotifyActions();
        SearchResults.CollectionChanged += (_, _) => NotifySearch();
    }

    public PagedDirectory<FriendEntry, PlayerDirectoryCursor> FriendsPage { get; }
    public ObservableCollection<FriendEntry> Friends => FriendsPage.Items;
    public IReadOnlyList<FriendEntry> FriendsByPresence => Friends.OrderByDescending(friend => friend.IsOnline == true).ToArray();
    public string OnlineText => Text.Get("Friends.Online");
    public string OfflineText => Text.Get("Friends.Offline");
    public ObservableCollection<PlayerSearchEntry> SearchResults { get; } = new();
    public PagedDirectory<FriendshipInvitationEntry, PlayerDirectoryCursor> RequestsPage { get; }
    public ObservableCollection<FriendshipInvitationEntry> PendingRequests => RequestsPage.Items;
    public string SearchTerm
    {
        get => _searchTerm;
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
        get => _requestError;
        private set => SetProperty(ref _requestError, value);
    }

    public string SearchError
    {
        get => _searchError;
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
    public string SearchStatus => IsSearching ? Text.Get("SocialUi.Searching")
        : _hasSearch && !HasSearchResults ? Text.Get("SocialUi.NoResults") : string.Empty;

    public string SelectedRelationText => SearchResults.FirstOrDefault(row => row.PlayerId == SelectedSearchPlayerId)
        is { } item ? DescribeRelation(item) : string.Empty;

    public bool CanSendRequest => !IsBusy
        && SearchResults.FirstOrDefault(item => item.PlayerId == SelectedSearchPlayerId)
            is { Relation: PlayerRelation.None } row && !PendingRequests.Any(request => request.SenderId == row.PlayerId)
        && !Friends.Any(friend => friend.PlayerId == row.PlayerId);
    public bool CanRemoveFriend => !IsBusy && SelectedPlayerId != Guid.Empty;
    public bool CanRespond => !IsBusy && PendingSenderId != Guid.Empty;
    public IAsyncRelayCommand ReloadFriendsCommand { get; }
    public IAsyncRelayCommand ReloadRequestsCommand { get; }
    public Guid SelectedSearchPlayerId
    {
        get => _selectedSearchPlayerId;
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
        get => _selectedPlayerId;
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
        get => _pendingSenderId;
        set
        {
            if (SetProperty(ref _pendingSenderId, value))
            {
                NotifyActions();
            }
        }
    }
    public IAsyncRelayCommand RefreshCommand { get; }
    public IAsyncRelayCommand SearchCommand { get; }
    public IAsyncRelayCommand SendRequestCommand { get; }
    public IAsyncRelayCommand AcceptCommand { get; }
    public IAsyncRelayCommand RejectCommand { get; }
    public IAsyncRelayCommand RemoveCommand { get; }

    public async Task RefreshAsync()
    {
        if (Operation.GetRegisteredGeneration() is { } session)
        {
            long generation = _pageGeneration;
            await FriendsPage.RefreshAsync(session);
            if (generation == _pageGeneration && Operation.IsCurrent(session))
            {
                await RequestsPage.RefreshAsync(session);
            }
        }
    }

    private Task RefreshFriendsAsync()
    {
        return Operation.GetRegisteredGeneration() is { } session
            ? FriendsPage.RefreshAsync(session) : Task.CompletedTask;
    }

    internal Task RefreshRequestsAsync()
    {
        return Operation.GetRegisteredGeneration() is { } session
            ? RequestsPage.RefreshAsync(session) : Task.CompletedTask;
    }

    internal void ResetPages()
    {
        _pageGeneration++;
        InvalidateSearch();
        RequestError = string.Empty;
        ClearError();
        FriendsPage.Reset();
        RequestsPage.Reset();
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
                var result = await Operation.RunAsync(session, token => _client.SearchPlayers(query, token));
                if (revision == _searchRevision && Operation.Check(result, session))
                {
                    ApplySearch(result);
                }
            }
            catch (Exception)
            {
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

    private void OnFriendsChanged(object? sender, NotifyCollectionChangedEventArgs args)
    {
        NotifyActions();
        if (args.Action == NotifyCollectionChangedAction.Reset)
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
                if (!Operation.Check(result, session))
                {
                    return;
                }
                if (navigation == _pageGeneration && search == _searchRevision)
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
            }
            catch (Exception)
            {
                if (navigation == _pageGeneration && search == _searchRevision && Operation.IsCurrent(session))
                {
                    ErrorMessage = Text.Get("Social.RequestFailed");
                }
            }
            finally
            {
                CompleteOperation(session);
            }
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
                ("Social.RequestFailed", () => RefreshIfCurrent(generation)),
                message => SetMutationError(generation, message, request: true));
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
                ("Social.RequestFailed", () => RefreshIfCurrent(generation)),
                message => SetMutationError(generation, message, request: false));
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

    internal void ClearRequestError()
    {
        if (!IsBusy)
        {
            RequestError = string.Empty;
        }
    }

    public void Reset()
    {
        IsBusy = false;
        ResetPages();
        SearchResults.Clear();
        SelectedPlayerId = Guid.Empty;
        SelectedSearchPlayerId = Guid.Empty;
        PendingSenderId = Guid.Empty;
        SearchTerm = string.Empty; ClearError();
    }
}

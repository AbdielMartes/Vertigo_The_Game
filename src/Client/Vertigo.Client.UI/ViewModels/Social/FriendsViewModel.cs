using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Vertigo.Client.Core.Sessions;
using System.Collections.ObjectModel;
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
        SearchCommand = new AsyncRelayCommand(SearchAsync);
        SendRequestCommand = new AsyncRelayCommand(SendRequestAsync);
        AcceptCommand = new AsyncRelayCommand(() => RespondAsync(true));
        RejectCommand = new AsyncRelayCommand(() => RespondAsync(false));
        RemoveCommand = new AsyncRelayCommand(RemoveAsync);
    }

    public PagedDirectory<FriendEntry, PlayerDirectoryCursor> FriendsPage { get; }
    public ObservableCollection<FriendEntry> Friends => FriendsPage.Items;
    public ObservableCollection<PlayerSearchEntry> SearchResults { get; } = new();
    public PagedDirectory<FriendshipInvitationEntry, PlayerDirectoryCursor> RequestsPage { get; }
    public ObservableCollection<FriendshipInvitationEntry> PendingRequests => RequestsPage.Items;
    public string SearchTerm { get => _searchTerm; set => SetProperty(ref _searchTerm, value); }
    public Guid SelectedSearchPlayerId
    {
        get => _selectedSearchPlayerId;
        set => SetProperty(ref _selectedSearchPlayerId, value);
    }

    public Guid SelectedPlayerId { get => _selectedPlayerId; set => SetProperty(ref _selectedPlayerId, value); }
    public Guid PendingSenderId { get => _pendingSenderId; set => SetProperty(ref _pendingSenderId, value); }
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

    internal void ResetPages()
    {
        _pageGeneration++;
        FriendsPage.Reset();
        RequestsPage.Reset();
    }

    private async Task SearchAsync()
    {
        if (IsBusy || SearchTerm.Trim().Length < 3)
        {
            ErrorMessage = Text.Get("Social.SearchLength");
        }
        else if (Operation.GetRegisteredGeneration() is { } session)
        {
            IsBusy = true;
            try
            {
                ClientResult<List<PlayerSearchEntry>> result = await Operation.RunAsync(session,
                    token => _client.SearchPlayers(SearchTerm.Trim(), token));
                if (!Operation.Check(result, session))
                {
                    return;
                }
                if (!result.IsSuccess || result.Value is null)
                {
                    ErrorMessage = Operation.Error(result, "Social.SearchFailed");
                }
                else
                {
                    SearchResults.Clear();
                    foreach (PlayerSearchEntry player in result.Value) SearchResults.Add(player);
                    ClearError();
                }
            }
            catch (Exception)
            {
                if (Operation.IsCurrent(session))
                {
                    ErrorMessage = Text.Get("Social.SearchFailed");
                }
            }
            finally
            {
                CompleteOperation(session);
            }
        }
    }

    private async Task SendRequestAsync()
    {
        if (!IsBusy && SelectedSearchPlayerId != Guid.Empty && Operation.GetRegisteredGeneration() is { } session)
        {
            Guid targetPlayerId = SelectedSearchPlayerId;
            IsBusy = true;
            try
            {
                ClientResult<PlayerRelation> result = await Operation.RunAsync(session,
                    token => _client.SendFriendRequest(targetPlayerId, token));
                if (!Operation.Check(result, session))
                {
                    return;
                }
                ErrorMessage = result.IsSuccess ? string.Empty : Operation.Error(result, "Social.RequestFailed");
            }
            catch (Exception)
            {
                if (Operation.IsCurrent(session))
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

    private async Task RespondAsync(bool accept)
    {
        if (!IsBusy && PendingRequests.Any(item => item.SenderId == PendingSenderId)
            && Operation.GetRegisteredGeneration() is { } session)
        {
            Guid playerId = PendingSenderId;
            IsBusy = true;
            try
            {
                ClientResult<bool> result = await Operation.RunAsync(session,
                    token => _client.RespondToFriendship(playerId, accept, token));
                bool isCurrent = Operation.Check(result, session);
                if (isCurrent && (!result.IsSuccess || !result.Value))
                {
                    ErrorMessage = Operation.Error(result, "Social.RequestFailed");
                }
                if (!isCurrent || !result.IsSuccess || !result.Value)
                {
                    return;
                }
            }
            catch (Exception)
            {
                if (Operation.IsCurrent(session))
                {
                    ErrorMessage = Text.Get("Social.RequestFailed");
                }
            }
            finally
            {
                CompleteOperation(session);
            }
            if (Operation.IsCurrent(session))
            {
                await RefreshAsync();
            }
        }
    }

    private async Task RemoveAsync()
    {
        if (!IsBusy && Friends.Any(item => item.PlayerId == SelectedPlayerId)
            && Operation.GetRegisteredGeneration() is { } session)
        {
            Guid playerId = SelectedPlayerId;
            IsBusy = true;
            try
            {
                ClientResult<bool> result = await Operation.RunAsync(session,
                    token => _client.RemoveFriendship(playerId, token));
                bool isCurrent = Operation.Check(result, session);
                if (isCurrent && (!result.IsSuccess || !result.Value))
                {
                    ErrorMessage = Operation.Error(result, "Social.RequestFailed");
                }
                if (!isCurrent || !result.IsSuccess || !result.Value)
                {
                    return;
                }
            }
            catch (Exception)
            {
                if (Operation.IsCurrent(session))
                {
                    ErrorMessage = Text.Get("Social.RequestFailed");
                }
            }
            finally
            {
                CompleteOperation(session);
            }
            if (Operation.IsCurrent(session))
            {
                await RefreshAsync();
            }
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

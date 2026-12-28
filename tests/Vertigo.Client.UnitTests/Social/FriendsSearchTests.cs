using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels.Social;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Social;

public sealed class FriendsSearchTests
{
    [Fact]
    public async Task Search_NoMatchingPlayers_ClearsPreviousResults()
    {
        FriendshipClient client = new();
        client.Search = term => ClientResult<List<PlayerSearchEntry>>.Success(
            term == "Builder" ? [Player(term)] : []);
        FriendsViewModel model = CreateModel(client);
        model.SearchTerm = "Builder";
        await model.SearchCommand.ExecuteAsync(null);

        model.SearchTerm = "InventedPlayer";
        await model.SearchCommand.ExecuteAsync(null);

        Assert.Empty(model.SearchResults);
    }

    [Fact]
    public async Task Search_NewTermSupersedesPendingResult_MatchesUsername()
    {
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        FriendshipClient client = new();
        client.Search = term =>
        {
            if (term == "First")
            {
                entered.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
            }

            return ClientResult<List<PlayerSearchEntry>>.Success([Player(term)]);
        };
        FriendsViewModel model = CreateModel(client);
        model.SearchTerm = " First ";
        Task older = model.SearchCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await model.SearchCommand.ExecuteAsync(null);
            model.SearchTerm = "Second";
            await model.SearchCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await older.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal("Second", model.SearchResults.First().Username);
    }

    [Fact]
    public async Task Search_NewTermSupersedesPendingResult_HasOneSearchResults()
    {
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        FriendshipClient client = new();
        client.Search = term =>
        {
            if (term == "First")
            {
                entered.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
            }

            return ClientResult<List<PlayerSearchEntry>>.Success([Player(term)]);
        };
        FriendsViewModel model = CreateModel(client);
        model.SearchTerm = " First ";
        Task older = model.SearchCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await model.SearchCommand.ExecuteAsync(null);
            model.SearchTerm = "Second";
            await model.SearchCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await older.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Single(model.SearchResults);
    }

    [Fact]
    public async Task Search_NewTermSupersedesPendingResult_MatchesSearches()
    {
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        FriendshipClient client = new();
        client.Search = term =>
        {
            if (term == "First")
            {
                entered.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
            }

            return ClientResult<List<PlayerSearchEntry>>.Success([Player(term)]);
        };
        FriendsViewModel model = CreateModel(client);
        model.SearchTerm = " First ";
        Task older = model.SearchCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            await model.SearchCommand.ExecuteAsync(null);
            model.SearchTerm = "Second";
            await model.SearchCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await older.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.Equal(2, client.Searches);
    }

    [Fact]
    public async Task SendRequest_KnownRelationsAndSuccessfulFirstRequest_MatchesRelationRequestSent()
    {
        FriendshipClient client = new();
        PlayerSearchEntry found = Player("Friend");
        client.Search = _ => ClientResult<List<PlayerSearchEntry>>.Success([found]);
        FriendsViewModel model = CreateModel(client);
        model.SearchTerm = "Friend";
        await model.SearchCommand.ExecuteAsync(null);
        model.SelectedSearchPlayerId = found.PlayerId;

        await model.SendRequestCommand.ExecuteAsync(null);
        await model.SendRequestCommand.ExecuteAsync(null);

        Assert.Equal(PlayerRelation.RequestSent, found.Relation);
    }

    [Fact]
    public async Task SendRequest_KnownRelationsAndSuccessfulFirstRequest_MatchesSends()
    {
        FriendshipClient client = new();
        PlayerSearchEntry found = Player("Friend");
        client.Search = _ => ClientResult<List<PlayerSearchEntry>>.Success([found]);
        FriendsViewModel model = CreateModel(client);
        model.SearchTerm = "Friend";
        await model.SearchCommand.ExecuteAsync(null);
        model.SelectedSearchPlayerId = found.PlayerId;

        await model.SendRequestCommand.ExecuteAsync(null);
        await model.SendRequestCommand.ExecuteAsync(null);

        Assert.Equal(1, client.Sends);
    }

    [Fact]
    public async Task SendRequest_KnownRelationsAndSuccessfulFirstRequest_RejectsCanSendRequest()
    {
        FriendshipClient client = new();
        PlayerSearchEntry found = Player("Friend");
        client.Search = _ => ClientResult<List<PlayerSearchEntry>>.Success([found]);
        FriendsViewModel model = CreateModel(client);
        model.SearchTerm = "Friend";
        await model.SearchCommand.ExecuteAsync(null);
        model.SelectedSearchPlayerId = found.PlayerId;

        await model.SendRequestCommand.ExecuteAsync(null);
        await model.SendRequestCommand.ExecuteAsync(null);

        Assert.False(model.CanSendRequest);
    }

    [Fact]
    public async Task SendRequest_LostReply_MatchesRelation()
    {
        Guid target = Guid.NewGuid();
        FriendshipClient client = new()
        {
            SendResult = ClientResult<PlayerRelation>.TechnicalFailure(FailureKind.Timeout)
        };
        client.Search = _ => ClientResult<List<PlayerSearchEntry>>.Success([new PlayerSearchEntry
        {
            PlayerId = target, Username = "Builder",
            Relation = client.Sends == 0 ? PlayerRelation.None : PlayerRelation.RequestSent
        }]);
        FriendsViewModel model = CreateModel(client);
        model.SearchTerm = "Builder";
        await model.SearchCommand.ExecuteAsync(null);
        model.SelectedSearchPlayerId = target;

        await model.SendRequestCommand.ExecuteAsync(null);

        Assert.Equal(PlayerRelation.RequestSent, model.SearchResults.Single().Relation);
    }

    [Fact]
    public async Task SendRequest_LostReply_MatchesSends()
    {
        Guid target = Guid.NewGuid();
        FriendshipClient client = new()
        {
            SendResult = ClientResult<PlayerRelation>.TechnicalFailure(FailureKind.Timeout)
        };
        client.Search = _ => ClientResult<List<PlayerSearchEntry>>.Success([new PlayerSearchEntry
        {
            PlayerId = target, Username = "Builder",
            Relation = client.Sends == 0 ? PlayerRelation.None : PlayerRelation.RequestSent
        }]);
        FriendsViewModel model = CreateModel(client);
        model.SearchTerm = "Builder";
        await model.SearchCommand.ExecuteAsync(null);
        model.SelectedSearchPlayerId = target;

        await model.SendRequestCommand.ExecuteAsync(null);

        Assert.Equal(1, client.Sends);
    }

    [Fact]
    public async Task SendRequest_LostReply_MatchesSearches()
    {
        Guid target = Guid.NewGuid();
        FriendshipClient client = new()
        {
            SendResult = ClientResult<PlayerRelation>.TechnicalFailure(FailureKind.Timeout)
        };
        client.Search = _ => ClientResult<List<PlayerSearchEntry>>.Success([new PlayerSearchEntry
        {
            PlayerId = target, Username = "Builder",
            Relation = client.Sends == 0 ? PlayerRelation.None : PlayerRelation.RequestSent
        }]);
        FriendsViewModel model = CreateModel(client);
        model.SearchTerm = "Builder";
        await model.SearchCommand.ExecuteAsync(null);
        model.SelectedSearchPlayerId = target;

        await model.SendRequestCommand.ExecuteAsync(null);

        Assert.Equal(2, client.Searches);
    }

    [Fact]
    public async Task Respond_FailedRequest_FillsRequestError()
    {
        FriendshipClient client = new();
        FriendsViewModel model = CreateModel(client);
        Guid senderId = Guid.NewGuid();
        model.PendingRequests.Add(new FriendshipInvitationEntry { SenderId = senderId, SenderUsername = "Requester" });
        model.PendingSenderId = senderId;

        await model.AcceptCommand.ExecuteAsync(null);

        Assert.NotEmpty(model.RequestError);
    }

    [Fact]
    public async Task Respond_FailedRequest_LeavesErrorMessageEmpty()
    {
        FriendshipClient client = new();
        FriendsViewModel model = CreateModel(client);
        Guid senderId = Guid.NewGuid();
        model.PendingRequests.Add(new FriendshipInvitationEntry { SenderId = senderId, SenderUsername = "Requester" });
        model.PendingSenderId = senderId;

        await model.AcceptCommand.ExecuteAsync(null);

        Assert.Empty(model.ErrorMessage);
    }

    [Fact]
    public async Task Respond_FailedRequest_LeavesSearchErrorEmpty()
    {
        FriendshipClient client = new();
        FriendsViewModel model = CreateModel(client);
        Guid senderId = Guid.NewGuid();
        model.PendingRequests.Add(new FriendshipInvitationEntry { SenderId = senderId, SenderUsername = "Requester" });
        model.PendingSenderId = senderId;

        await model.AcceptCommand.ExecuteAsync(null);

        Assert.Empty(model.SearchError);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AcceptFriend_UnconfirmedReply_UsesAuthoritativeFriends(bool wasApplied)
    {
        Guid sender = Guid.NewGuid();
        FriendshipInvitationEntry pending = new() { SenderId = sender, SenderUsername = "Requester" };
        FriendshipClient client = new()
        {
            Response = ClientResult<bool>.TechnicalFailure(FailureKind.ChannelClosed),
            FriendRows = wasApplied ? [new FriendEntry { PlayerId = sender, Username = "Requester" }] : [],
            RequestRows = wasApplied ? [] : [pending]
        };
        FriendsViewModel model = CreateModel(client);
        model.PendingRequests.Add(pending);
        model.PendingSenderId = sender;

        await model.AcceptCommand.ExecuteAsync(null);

        Assert.Equal(client.FriendRows.Select(friend => friend.PlayerId),
            model.Friends.Select(friend => friend.PlayerId));
    }

    private static FriendsViewModel CreateModel(FriendshipClient client)
    {
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "Viewer", Token = Guid.NewGuid().ToString(),
            ExpiresAt = DateTime.UtcNow.AddMinutes(5)
        });
        TextLocalizer localizer = new();
        return new(client, new SocialOperation(session, new SessionGuard(session), new ClientErrorText(localizer)),
            localizer);
    }

    private static PlayerSearchEntry Player(string name)
    {
        return new() { PlayerId = Guid.NewGuid(), Username = name };
    }

    private sealed class SessionGuard(PlayerSession session) : ISessionGuard
    {
        public bool HasActiveSession()
        {
            return session.IsAuthenticated;
        }
        public bool IsCurrent(long generation)
        {
            return session.IsCurrent(generation);
        }
        public string? TakeInvalidationMessage()
        {
            return null;
        }
        public void Invalidate(long? generation = null, string? messageKey = null)
        {
            throw new InvalidOperationException("Unexpected session invalidation.");
        }
    }

    private sealed class FriendshipClient : IFriendshipClient
    {
        private int _searches;
        internal int Searches => _searches;
        internal int Sends { get; private set; }
        internal ClientResult<PlayerRelation> SendResult { get; set; } =
            ClientResult<PlayerRelation>.Success(PlayerRelation.RequestSent);
        internal Func<string, ClientResult<List<PlayerSearchEntry>>> Search { get; set; } =
            _ => ClientResult<List<PlayerSearchEntry>>.Success([]);
        internal ClientResult<bool> Response { get; set; } = ClientResult<bool>.TechnicalFailure(
            FailureKind.ServerUnreachable);
        internal List<FriendEntry> FriendRows { get; set; } = [];
        internal List<FriendshipInvitationEntry> RequestRows { get; set; } = [];

        public ClientResult<List<PlayerSearchEntry>> SearchPlayers(string searchTerm, string sessionToken)
        {
            Interlocked.Increment(ref _searches);
            return Search(searchTerm);
        }

        public ClientResult<PlayerRelation> SendFriendRequest(Guid targetPlayerId, string sessionToken)
        {
            Sends++;
            return SendResult;
        }

        public ClientResult<bool> RespondToFriendship(Guid senderPlayerId, bool accept, string sessionToken)
        {
            return Response;
        }
        public ClientResult<bool> RemoveFriendship(Guid otherPlayerId, string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<List<FriendEntry>> GetFriends(string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<List<FriendshipInvitationEntry>> GetPendingFriendRequests(string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>> GetFriendsPage(
            DirectoryPageRequest<PlayerDirectoryCursor> request, string sessionToken)
        {
            return ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(
                new() { Items = FriendRows });
        }
        public ClientResult<DirectoryPage<FriendshipInvitationEntry, PlayerDirectoryCursor>>
            GetPendingFriendRequestsPage(DirectoryPageRequest<PlayerDirectoryCursor> request, string sessionToken)
        {
            return ClientResult<DirectoryPage<FriendshipInvitationEntry, PlayerDirectoryCursor>>.Success(
                new() { Items = RequestRows });
        }
    }
}

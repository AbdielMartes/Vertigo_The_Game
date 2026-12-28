using System.Runtime.Serialization;
using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Testing;
using Xunit.Abstractions;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class MatchSyncNetTcpTests
{
    private readonly ITestOutputHelper _output;

    public MatchSyncNetTcpTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MatchActions_FutureRevision_ReturnsTypedFault(bool dismantle)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, _) = OpenMatch(server);
        ILobbyService lobby = server.Channel;

        Action action = () => SendAction(lobby, request, dismantle);

        Assert.Throws<FaultException<ServiceFault>>(action);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MatchActions_FutureRevision_ReturnsStaleRevisionCode(bool dismantle)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, _) = OpenMatch(server);
        ILobbyService lobby = server.Channel;

        Exception? failure = Record.Exception(() => SendAction(lobby, request, dismantle));

        Assert.Equal("MATCH_STALE_REVISION", (failure as FaultException<ServiceFault>)?.Detail.ErrorCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MatchActions_FutureRevision_ReturnsStaleRevisionMessage(bool dismantle)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, _) = OpenMatch(server);
        ILobbyService lobby = server.Channel;

        Exception? failure = Record.Exception(() => SendAction(lobby, request, dismantle));

        Assert.Equal("Match.Error.Stale", (failure as FaultException<ServiceFault>)?.Detail.MessageKey);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MatchActions_FutureRevision_KeepsRevision(bool dismantle)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, _) = OpenMatch(server);
        ILobbyService lobby = server.Channel;
        long revision = lobby.GetMatchUpdate(request).Revision;

        _ = Record.Exception(() => SendAction(lobby, request, dismantle));

        Assert.Equal(revision, lobby.GetMatchUpdate(request).Revision);
    }

    private static void SendAction(ILobbyService lobby, MatchSyncRequest request, bool dismantle)
    {
        long revision = lobby.GetMatchUpdate(request).Revision + 1;
        if (dismantle)
        {
            lobby.DismantleMatchTower(new MatchDismantleRequest
            {
                LobbyCode = request.LobbyCode,
                SessionToken = request.SessionToken,
                PilePosition = 1,
                ExpectedRevision = revision
            });
            return;
        }

        lobby.PlaceMatchCard(new MatchPlaceRequest
        {
            LobbyCode = request.LobbyCode,
            SessionToken = request.SessionToken,
            PilePosition = 1,
            CardNumber = 1,
            ExpectedRevision = revision
        });
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_MatchesBaseRevision()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        _ = MatchReads.Apply(delta, before, playerId);

        Assert.Equal(full.Revision, delta.BaseRevision);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_LeavesUnsetPlayers()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        _ = MatchReads.Apply(delta, before, playerId);

        Assert.Null(delta.Players);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_LeavesUnsetPiles()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        _ = MatchReads.Apply(delta, before, playerId);

        Assert.Null(delta.Piles);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_LeavesUnsetRounds()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        _ = MatchReads.Apply(delta, before, playerId);

        Assert.Null(delta.Rounds);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_LeavesUnsetPresence()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        _ = MatchReads.Apply(delta, before, playerId);

        Assert.Null(delta.Presence);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_LeavesUnsetVoting()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        _ = MatchReads.Apply(delta, before, playerId);

        Assert.Null(delta.Voting);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_LeavesUnsetTurn()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        _ = MatchReads.Apply(delta, before, playerId);

        Assert.Null(delta.Turn);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_LeavesUnsetRecentMoves()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        _ = MatchReads.Apply(delta, before, playerId);

        Assert.Null(delta.RecentMoves);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_LeavesUnsetHand()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        _ = MatchReads.Apply(delta, before, playerId);

        Assert.Null(delta.Hand);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_MatchesCards()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        MatchRead after = MatchReads.Apply(delta, before, playerId);

        Assert.Equal(TestValue.Require(before.Hand).Cards, TestValue.Require(after.Hand).Cards);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_MatchesTurnDeadlineUtc()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        MatchRead after = MatchReads.Apply(delta, before, playerId);

        Assert.Equal(before.Board.TurnDeadlineUtc, after.Board.TurnDeadlineUtc);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_ConfirmsServerTimeUtc()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        _ = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        MatchRead after = MatchReads.Apply(delta, before, playerId);

        Assert.True(after.Board.ServerTimeUtc >= before.Board.ServerTimeUtc);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_ConfirmsDeltaBytes()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        long fullBytes = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        _ = MatchReads.Apply(delta, before, playerId);
        long deltaBytes = Bytes(request) + Bytes(delta);
        _output.WriteLine($"Same revision, request + response XML data models: {fullBytes} → {deltaBytes} bytes.");

        Assert.True(deltaBytes < fullBytes);
    }

    [Fact]
    public async Task GetMatchUpdate_ClientAhead_LeavesUnsetBaseRevision()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        request.Known = new MatchSyncCursor { Revision = long.MaxValue };

        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);

        Assert.Null(full.BaseRevision);
    }

    [Fact]
    public async Task GetMatchUpdate_ClientAhead_MatchesMatchId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        request.Known = new MatchSyncCursor { Revision = long.MaxValue };

        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead state = MatchReads.Apply(full, null, playerId);

        Assert.Equal(request.MatchId, state.Board.MatchId);
    }

    [Fact]
    public async Task GetMatchUpdate_ClientAhead_MatchesPlayerId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        request.Known = new MatchSyncCursor { Revision = long.MaxValue };

        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead state = MatchReads.Apply(full, null, playerId);

        Assert.Equal(playerId, TestValue.Require(state.Hand).PlayerId);
    }

    [Fact]
    public async Task GetMatchUpdate_ValidSessionOutsideLobby_ThrowsServiceFault()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, _) = OpenMatch(server);
        request.SessionToken = server.Guests.Create().Token;

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => server.Channel.GetMatchUpdate(request));
    }

    [Fact]
    public async Task GetMatchUpdate_ValidSessionOutsideLobby_MatchesErrorCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, _) = OpenMatch(server);
        request.SessionToken = server.Guests.Create().Token;

        FaultException<ServiceFault> fault = (FaultException<ServiceFault>)(Record.Exception(() =>
            server.Channel.GetMatchUpdate(request)))!;

        Assert.Equal(ServiceErrorCodes.LobbyNotMember, fault.Detail.ErrorCode);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_HasOneExpulsionVotes()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = Assert.Single(
            channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_HasOneBoardExpulsionVotes()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = Assert.Single(rejected.Board.ExpulsionVotes);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_ConfirmsIsRejected()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        Assert.True(closed.IsRejected);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_MatchesVoteCount()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        Assert.Equal(1, closed.VoteCount);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_MatchesRejectedCount()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        Assert.Equal(1, closed.RejectedCount);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_ReturnsHand()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        _ = rejected.Board.ExpulsionVotes.First();

        Assert.NotNull(rejected.Hand);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_HasOneReadBoardExpulsionVotes()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = Assert.Single(channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_LeavesUnsetHand()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);

        Assert.Null(expelled.Hand);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_IncludesPlayerId()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);

        Assert.Contains(target.PlayerId, expelled.Board.ExpelledByVotePlayerIds);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_HasOneRecentMoves()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);
        MatchBoardMove departure = Assert.Single(expelled.Board.RecentMoves,
            move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_MatchesActionKind()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);
        MatchBoardMove departure = expelled.Board.RecentMoves
            .First(move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);

        Assert.Equal(MatchBoardActionKind.ExpelledByVote, departure.ActionKind);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_MatchesPlayerId()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);
        MatchBoardMove departure = expelled.Board.RecentMoves
            .First(move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);

        Assert.Equal(target.PlayerId, departure.PlayerId);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_HasOneBoardRecentMoves()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);
        _ = expelled.Board.RecentMoves.First();

        channel.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = lobby, MatchId = preparation.MatchId, SessionToken = target.Token
        });
        sync.Known = null;
        MatchRead reconnected = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);

        MatchBoardMove recovered = Assert.Single(reconnected.Board.RecentMoves,
            move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_MatchesRevision()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);
        MatchBoardMove departure = expelled.Board.RecentMoves
            .First(move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);

        channel.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = lobby, MatchId = preparation.MatchId, SessionToken = target.Token
        });
        sync.Known = null;
        MatchRead reconnected = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);

        MatchBoardMove recovered = reconnected.Board.RecentMoves
            .First(move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);

        Assert.Equal(departure.Revision, recovered.Revision);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_MatchesRecoveredActionKind()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);
        MatchBoardMove departure = expelled.Board.RecentMoves
            .First(move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);

        channel.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = lobby, MatchId = preparation.MatchId, SessionToken = target.Token
        });
        sync.Known = null;
        MatchRead reconnected = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);

        MatchBoardMove recovered = reconnected.Board.RecentMoves
            .First(move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);

        Assert.Equal(departure.ActionKind, recovered.ActionKind);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_MatchesRecoveredPlayerId()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);
        MatchBoardMove departure = expelled.Board.RecentMoves
            .First(move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);

        channel.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = lobby, MatchId = preparation.MatchId, SessionToken = target.Token
        });
        sync.Known = null;
        MatchRead reconnected = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);

        MatchBoardMove recovered = reconnected.Board.RecentMoves
            .First(move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);

        Assert.Equal(departure.PlayerId, recovered.PlayerId);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_MatchesPlayerUsername()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);
        MatchBoardMove departure = expelled.Board.RecentMoves
            .First(move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);

        channel.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = lobby, MatchId = preparation.MatchId, SessionToken = target.Token
        });
        sync.Known = null;
        MatchRead reconnected = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);

        MatchBoardMove recovered = reconnected.Board.RecentMoves
            .First(move => move.ActionKind == MatchBoardActionKind.ExpelledByVote);

        Assert.Equal(departure.PlayerUsername, recovered.PlayerUsername);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_LeavesUnsetReconnectedHand()
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession requester = server.RegisterPlayer();
        AuthenticatedSession voter = server.Guests.Create();
        AuthenticatedSession target = server.Guests.Create();
        string lobby = channel.CreateLobby(true, 3, requester.Token);
        channel.JoinLobby(lobby, voter.Token);
        channel.JoinLobby(lobby, target.Token);
        foreach (AuthenticatedSession player in new[] { requester, voter, target })
        {
            channel.SetReady(lobby, true, player.Token);
        }

        LobbyPreparation preparation = channel.StartMatch(lobby, requester.Token);
        MatchSyncRequest sync = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = target.Token
        };
        MatchRead initial = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = requester.Token,
            TargetPlayerId = target.PlayerId,
            ExpectedVotingRevision = initial.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        MatchExpulsionVoteRequest response = new()
        {
            LobbyCode = request.LobbyCode,
            MatchId = request.MatchId,
            SessionToken = voter.Token,
            TargetPlayerId = request.TargetPlayerId,
            ExpectedVotingRevision = request.ExpectedVotingRevision,
            Decision = MatchExpulsionDecision.Reject
        };

        channel.VoteToExpelMatchPlayer(request);
        MatchExpulsionVoteSummary ballot = channel.ReadBoard(request.LobbyCode,
            request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = rejected.Board.ExpulsionVotes.First();

        AdvanceAfterVote(server, clock, rejected);
        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes.First();
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);
        _ = expelled.Board.RecentMoves.First();

        channel.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = lobby, MatchId = preparation.MatchId, SessionToken = target.Token
        });
        sync.Known = null;
        MatchRead reconnected = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);

        _ = reconnected.Board.RecentMoves.First();

        Assert.Null(reconnected.Hand);
    }

    [Fact]
    public void Apply_DeltaAfterExpulsion_LeavesUnsetHand()
    {
        Guid self = Guid.NewGuid();
        MatchObservation before = new() { MatchId = Guid.NewGuid(), Revision = 5 };
        MatchPrivateHand hand = new() { MatchId = before.MatchId, PlayerId = self, Revision = 5, Cards = [12] };
        Guid instance = Guid.NewGuid();
        MatchSyncCursor original = Cursor((before.MatchId, self), (instance, 5), 1);
        MatchRead baseline = new(before, hand) { Cursor = original };
        MatchSyncCursor next = Cursor((before.MatchId, self), (instance, 6), 2);
        MatchSyncUpdate delta = new()
        {
            BaseRevision = 5,
            Cursor = next,
            ServerTimeUtc = DateTimeOffset.UnixEpoch,
            Presence = new MatchPresence { Expelled = [self], ExpelledByVote = [self] }
        };

        MatchRead received = MatchReads.Apply(delta, baseline, self);

        Assert.Null(received.Hand);
    }

    [Fact]
    public void Apply_DeltaAfterExpulsion_IncludesSelf()
    {
        Guid self = Guid.NewGuid();
        MatchObservation before = new() { MatchId = Guid.NewGuid(), Revision = 5 };
        MatchPrivateHand hand = new() { MatchId = before.MatchId, PlayerId = self, Revision = 5, Cards = [12] };
        Guid instance = Guid.NewGuid();
        MatchSyncCursor original = Cursor((before.MatchId, self), (instance, 5), 1);
        MatchRead baseline = new(before, hand) { Cursor = original };
        MatchSyncCursor next = Cursor((before.MatchId, self), (instance, 6), 2);
        MatchSyncUpdate delta = new()
        {
            BaseRevision = 5,
            Cursor = next,
            ServerTimeUtc = DateTimeOffset.UnixEpoch,
            Presence = new MatchPresence { Expelled = [self], ExpelledByVote = [self] }
        };

        MatchRead received = MatchReads.Apply(delta, baseline, self);

        Assert.Contains(self, received.Board.ExpelledPlayerIds);
    }

    [Fact]
    public void Apply_DeltaAfterExpulsion_IncludesSelfSelf()
    {
        Guid self = Guid.NewGuid();
        MatchObservation before = new() { MatchId = Guid.NewGuid(), Revision = 5 };
        MatchPrivateHand hand = new() { MatchId = before.MatchId, PlayerId = self, Revision = 5, Cards = [12] };
        Guid instance = Guid.NewGuid();
        MatchSyncCursor original = Cursor((before.MatchId, self), (instance, 5), 1);
        MatchRead baseline = new(before, hand) { Cursor = original };
        MatchSyncCursor next = Cursor((before.MatchId, self), (instance, 6), 2);
        MatchSyncUpdate delta = new()
        {
            BaseRevision = 5,
            Cursor = next,
            ServerTimeUtc = DateTimeOffset.UnixEpoch,
            Presence = new MatchPresence { Expelled = [self], ExpelledByVote = [self] }
        };

        MatchRead received = MatchReads.Apply(delta, baseline, self);

        Assert.Contains(self, received.Board.ExpelledByVotePlayerIds);
    }

    [Fact]
    public void Apply_DeltaAfterExpulsion_ThrowsInvalidDataException()
    {
        Guid self = Guid.NewGuid();
        MatchObservation before = new() { MatchId = Guid.NewGuid(), Revision = 5 };
        MatchPrivateHand hand = new() { MatchId = before.MatchId, PlayerId = self, Revision = 5, Cards = [12] };
        Guid instance = Guid.NewGuid();
        MatchSyncCursor original = Cursor((before.MatchId, self), (instance, 5), 1);
        MatchRead baseline = new(before, hand) { Cursor = original };
        MatchSyncCursor next = Cursor((before.MatchId, self), (instance, 6), 2);
        MatchSyncUpdate delta = new()
        {
            BaseRevision = 5,
            Cursor = next,
            ServerTimeUtc = DateTimeOffset.UnixEpoch,
            Presence = new MatchPresence { Expelled = [self], ExpelledByVote = [self] }
        };

        _ = MatchReads.Apply(delta, baseline, self);

        Assert.Throws<InvalidDataException>(() => MatchReads.Apply(delta, null, self));
    }

    [Fact]
    public void Apply_DeltaAfterExpulsion_RejectsApply()
    {
        Guid self = Guid.NewGuid();
        MatchObservation before = new() { MatchId = Guid.NewGuid(), Revision = 5 };
        MatchPrivateHand hand = new() { MatchId = before.MatchId, PlayerId = self, Revision = 5, Cards = [12] };
        Guid instance = Guid.NewGuid();
        MatchSyncCursor original = Cursor((before.MatchId, self), (instance, 5), 1);
        MatchRead baseline = new(before, hand) { Cursor = original };
        MatchSyncCursor next = Cursor((before.MatchId, self), (instance, 6), 2);
        MatchSyncUpdate delta = new()
        {
            BaseRevision = 5,
            Cursor = next,
            ServerTimeUtc = DateTimeOffset.UnixEpoch,
            Presence = new MatchPresence { Expelled = [self], ExpelledByVote = [self] }
        };

        _ = MatchReads.Apply(delta, baseline, self);
        Record.Exception(() => MatchReads.Apply(delta, null, self));

        delta.Hand = new MatchPrivateHand { MatchId = before.MatchId, PlayerId = Guid.NewGuid(), Revision = 6 };

        Assert.Throws<InvalidDataException>(() => MatchReads.Apply(delta, baseline, self));
    }

    [Fact]
    public void Apply_DeltaAfterExpulsion_RejectsMatchReadsApply()
    {
        Guid self = Guid.NewGuid();
        MatchObservation before = new() { MatchId = Guid.NewGuid(), Revision = 5 };
        MatchPrivateHand hand = new() { MatchId = before.MatchId, PlayerId = self, Revision = 5, Cards = [12] };
        Guid instance = Guid.NewGuid();
        MatchSyncCursor original = Cursor((before.MatchId, self), (instance, 5), 1);
        MatchRead baseline = new(before, hand) { Cursor = original };
        MatchSyncCursor next = Cursor((before.MatchId, self), (instance, 6), 2);
        MatchSyncUpdate delta = new()
        {
            BaseRevision = 5,
            Cursor = next,
            ServerTimeUtc = DateTimeOffset.UnixEpoch,
            Presence = new MatchPresence { Expelled = [self], ExpelledByVote = [self] }
        };

        _ = MatchReads.Apply(delta, baseline, self);
        Record.Exception(() => MatchReads.Apply(delta, null, self));

        delta.Hand = new MatchPrivateHand { MatchId = before.MatchId, PlayerId = Guid.NewGuid(), Revision = 6 };
        Record.Exception(() => MatchReads.Apply(delta, baseline, self));
        delta.Hand = null;
        delta.Presence = null;

        Assert.Throws<InvalidDataException>(() => MatchReads.Apply(delta, baseline, self));
    }

    private static MatchSyncCursor Cursor((Guid Match, Guid Player) identity, (Guid Id, long Revision) instance,
        long presenceAndHand)
    {
        return new MatchSyncCursor
        {
            MatchId = identity.Match, PlayerId = identity.Player, Instance = instance.Id,
            Revision = instance.Revision, Piles = 1, Players = 1, RecentMoves = 1,
            Rounds = 1, Turn = 1, Presence = presenceAndHand, Voting = 1, Hand = presenceAndHand
        };
    }

    private static (MatchSyncRequest Request, Guid PlayerId) OpenMatch(LobbyHarness server)
    {
        ILobbyService channel = server.Channel;
        AuthenticatedSession first = server.RegisterPlayer();
        string otherToken = server.Guests.Create().Token;
        string lobby = channel.CreateLobby(true, 2, first.Token);
        channel.JoinLobby(lobby, otherToken);
        channel.SetReady(lobby, true, first.Token);
        channel.SetReady(lobby, true, otherToken);
        LobbyPreparation preparation = channel.StartMatch(lobby, first.Token);
        return (new MatchSyncRequest
        {
            LobbyCode = lobby,
            MatchId = preparation.MatchId,
            SessionToken = first.Token
        }, first.PlayerId);
    }

    private static long Bytes<T>(T message)
    {
        using MemoryStream stream = new();
        new DataContractSerializer(typeof(T)).WriteObject(stream, message);
        return stream.Length;
    }
    [Theory]
    [InlineData(59, false)]
    [InlineData(60, true)]
    public async Task VoteToExpelMatchPlayer_GlobalWait_UsesClosingTime(int seconds, bool canOpen)
    {
        VoteClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        ILobbyService channel = server.Channel;
        AuthenticatedSession[] players = Enumerable.Range(0, 4).Select(_ => server.RegisterPlayer()).ToArray();
        string code = channel.CreateLobby(true, 4, players[0].Token);
        foreach (AuthenticatedSession player in players.Skip(1))
        {
            channel.JoinLobby(code, player.Token);
        }

        foreach (AuthenticatedSession player in players)
        {
            channel.SetReady(code, true, player.Token);
        }

        Guid match = channel.StartMatch(code, players[0].Token).MatchId;
        MatchRead before = channel.ReadMatch(code, players[0].Token);
        MatchExpulsionVoteRequest vote = new()
        {
            LobbyCode = code, MatchId = match, SessionToken = players[0].Token,
            TargetPlayerId = players[1].PlayerId, ExpectedVotingRevision = before.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };
        _ = channel.VoteToExpelMatchPlayer(vote);
        vote.BallotId = channel.ReadBoard(code, players[0].Token).ExpulsionVotes.Single().BallotId;
        vote.SessionToken = players[2].Token;
        vote.Decision = MatchExpulsionDecision.Reject;
        clock.Set(clock.GetUtcNow().AddSeconds(5));
        _ = channel.VoteToExpelMatchPlayer(vote);
        DateTimeOffset closesAt = clock.GetUtcNow();
        clock.Set(TestValue.Require(before.Board.TurnDeadlineUtc));
        server.Services.GetRequiredService<LobbyService>().ProcessExpiredMatchTurns();
        clock.Set(closesAt.AddSeconds(seconds));
        var eligible = channel.ReadBoard(code, players[0].Token);
        vote.BallotId = 0;
        vote.ExpectedVotingRevision = eligible.VotingRevision;
        vote.TargetPlayerId = players[3].PlayerId;
        vote.Decision = MatchExpulsionDecision.Request;

        ServiceFault? fault = (Record.Exception(() => channel.VoteToExpelMatchPlayer(vote))
            as FaultException<ServiceFault>)?.Detail;
        var after = channel.ReadBoard(code, players[0].Token);

        Assert.Equal((canOpen ? null : ServiceErrorCodes.MatchVoteCooldown,
            canOpen ? null : ServiceMessageKeys.MatchVoteCooldown, canOpen),
            (fault?.ErrorCode, fault?.MessageKey, after.ExpulsionVotes.Any(ballot => ballot.TargetPlayerId
                == players[3].PlayerId)));
    }

    private static void AdvanceAfterVote(LobbyHarness server, VoteClock clock, MatchRead closed)
    {
        DateTimeOffset canVoteAt = clock.GetUtcNow().AddSeconds(60);
        clock.Set(TestValue.Require(closed.Board.TurnDeadlineUtc));
        server.Services.GetRequiredService<LobbyService>().ProcessExpiredMatchTurns();
        clock.Set(canVoteAt);
    }

    private sealed class VoteClock : TimeProvider
    {
        private long _ticks = DateTimeOffset.UtcNow.UtcTicks;

        public override DateTimeOffset GetUtcNow()
        {
            return new DateTimeOffset(Interlocked.Read(ref _ticks), TimeSpan.Zero);
        }

        public void Set(DateTimeOffset time)
        {
            Interlocked.Exchange(ref _ticks, time.UtcTicks);
        }
    }

}

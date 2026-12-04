using System.Runtime.Serialization;
using System.ServiceModel;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.PlayerManagement.Authentication.Models;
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
    public async Task MatchActions_FutureRevision_PreservePublicFaultAndMatchRevision(bool dismantle)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, _) = OpenMatch(server);
        ILobbyService lobby = server.Channel;
        long revision = lobby.GetMatchUpdate(request).Revision;

        FaultException<ServiceFault> fault;
        if (dismantle)
        {
            MatchDismantleRequest action = new()
            {
                LobbyCode = request.LobbyCode,
                SessionToken = request.SessionToken,
                PilePosition = 1,
                ExpectedRevision = revision + 1
            };
            fault = Assert.Throws<FaultException<ServiceFault>>(() => lobby.DismantleMatchTower(action));
        }
        else
        {
            MatchPlaceRequest action = new()
            {
                LobbyCode = request.LobbyCode,
                SessionToken = request.SessionToken,
                PilePosition = 1,
                CardNumber = 1,
                ExpectedRevision = revision + 1
            };
            fault = Assert.Throws<FaultException<ServiceFault>>(() => lobby.PlaceMatchCard(action));
        }

        Assert.Equal("MATCH_STALE_REVISION", fault.Detail.ErrorCode);
        Assert.Equal("Match.Error.Stale", fault.Detail.MessageKey);
        Assert.Equal(revision, lobby.GetMatchUpdate(request).Revision);
    }

    [Fact]
    public async Task GetMatchUpdate_AlreadyCurrent_OmitsGroupsAndHand()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);
        MatchRead before = MatchReads.Apply(full, null, playerId);
        long fullBytes = Bytes(request) + Bytes(full);
        request.Known = MatchReads.Describe(before);

        MatchSyncUpdate delta = server.Channel.GetMatchUpdate(request);
        MatchRead after = MatchReads.Apply(delta, before, playerId);

        Assert.Equal(full.Revision, delta.BaseRevision);
        Assert.Null(delta.Players);
        Assert.Null(delta.Piles);
        Assert.Null(delta.Rounds);
        Assert.Null(delta.Presence);
        Assert.Null(delta.Voting);
        Assert.Null(delta.Turn);
        Assert.Null(delta.RecentMoves);
        Assert.Null(delta.Hand);
        Assert.Equal(TestValue.Require(before.Hand).Cards, TestValue.Require(after.Hand).Cards);
        Assert.Equal(before.Board.TurnDeadlineUtc, after.Board.TurnDeadlineUtc);
        Assert.True(after.Board.ServerTimeUtc >= before.Board.ServerTimeUtc);
        long deltaBytes = Bytes(request) + Bytes(delta);
        _output.WriteLine($"Same revision, request + response XML data models: {fullBytes} → {deltaBytes} bytes.");
        Assert.True(deltaBytes < fullBytes);
    }

    [Fact]
    public async Task GetMatchUpdate_ClientAhead_SendsFullState()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, Guid playerId) = OpenMatch(server);
        request.Known = new MatchSyncCursor { Revision = long.MaxValue };

        MatchSyncUpdate full = server.Channel.GetMatchUpdate(request);

        Assert.Null(full.BaseRevision);
        MatchRead state = MatchReads.Apply(full, null, playerId);
        Assert.Equal(request.MatchId, state.Board.MatchId);
        Assert.Equal(playerId, TestValue.Require(state.Hand).PlayerId);
    }

    [Fact]
    public async Task GetMatchUpdate_ValidSessionOutsideLobby_RejectsTheRead()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        (MatchSyncRequest request, _) = OpenMatch(server);
        request.SessionToken = server.Guests.Create().Token;

        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => server.Channel.GetMatchUpdate(request));

        Assert.Equal(ServiceErrorCodes.LobbyNotMember, fault.Detail.ErrorCode);
    }

    [Fact]
    public async Task VoteToExpelMatchPlayer_RejectionAndExpulsion_NotifiesTargetOverNetTcp()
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
        MatchExpulsionVoteSummary ballot = Assert.Single(
            channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes);
        response.BallotId = ballot.BallotId;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(initial);
        MatchRead rejected = MatchReads.Apply(channel.GetMatchUpdate(sync), initial, target.PlayerId);

        MatchExpulsionVoteSummary closed = Assert.Single(rejected.Board.ExpulsionVotes);
        Assert.True(closed.IsRejected);
        Assert.Equal(1, closed.VoteCount);
        Assert.Equal(1, closed.RejectedCount);
        Assert.NotNull(rejected.Hand);

        request.BallotId = closed.BallotId;
        channel.VoteToExpelMatchPlayer(request);
        ballot = Assert.Single(channel.ReadBoard(request.LobbyCode, request.SessionToken).ExpulsionVotes);
        response.BallotId = ballot.BallotId;
        response.Decision = MatchExpulsionDecision.Accept;
        channel.VoteToExpelMatchPlayer(response);
        sync.Known = MatchReads.Describe(rejected);
        MatchRead expelled = MatchReads.Apply(channel.GetMatchUpdate(sync), rejected, target.PlayerId);

        Assert.Null(expelled.Hand);
        Assert.Contains(target.PlayerId, expelled.Board.ExpelledByVotePlayerIds);
        MatchBoardMove departure = Assert.Single(expelled.Board.RecentMoves);
        Assert.Equal(MatchBoardActionKind.ExpelledByVote, departure.ActionKind);
        Assert.Equal(target.PlayerId, departure.PlayerId);

        channel.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = lobby, MatchId = preparation.MatchId, SessionToken = target.Token
        });
        sync.Known = null;
        MatchRead reconnected = MatchReads.Apply(channel.GetMatchUpdate(sync), null, target.PlayerId);

        MatchBoardMove recovered = Assert.Single(reconnected.Board.RecentMoves);
        Assert.Equal((departure.Revision, departure.ActionKind, departure.PlayerId, departure.PlayerUsername),
            (recovered.Revision, recovered.ActionKind, recovered.PlayerId, recovered.PlayerUsername));
        Assert.Null(reconnected.Hand);
    }

    [Fact]
    public void Apply_DeltaAfterExpulsion_ClearsHandAndRejectsWrongBase()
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
        Assert.Contains(self, received.Board.ExpelledPlayerIds);
        Assert.Contains(self, received.Board.ExpelledByVotePlayerIds);
        Assert.Throws<InvalidDataException>(() => MatchReads.Apply(delta, null, self));

        delta.Hand = new MatchPrivateHand { MatchId = before.MatchId, PlayerId = Guid.NewGuid(), Revision = 6 };
        Assert.Throws<InvalidDataException>(() => MatchReads.Apply(delta, baseline, self));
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
}

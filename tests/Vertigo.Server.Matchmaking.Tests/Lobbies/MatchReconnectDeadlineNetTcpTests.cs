using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed partial class MatchReconnectDeadlineNetTcpTests
{
    [Theory]
    [InlineData(-1L, true)]
    [InlineData(0L, false)]
    [InlineData(1L, false)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_KeepsRevisionUntilTurnDeadline(
        long offset, bool canReconnect)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect);

        Assert.Equal(trace.Started.Revision, trace.BeforeDeadline);
    }

    [Theory]
    [InlineData(-1L, true)]
    [InlineData(0L, false)]
    [InlineData(1L, false)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_SkipsDisconnectedTurnAtDeadline(
        long offset, bool canReconnect)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect);

        Assert.Equal(MatchBoardActionKind.TurnSkipped, trace.Skipped.RecentMoves.Last().ActionKind);
    }

    [Theory]
    [InlineData(-1L, true)]
    [InlineData(0L, false)]
    [InlineData(1L, false)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_HandsTurnToAnotherPlayer(long offset, bool canReconnect)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect);

        Assert.NotEqual(trace.PlayerId, trace.Skipped.CurrentTurnPlayerId);
    }

    [Theory]
    [InlineData(-1L, true)]
    [InlineData(0L, false)]
    [InlineData(1L, false)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ReservesSixtySecondGracePeriod(
        long offset, bool canReconnect)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect);

        Assert.Equal(TestValue.Require(trace.Started.TurnDeadlineUtc).AddSeconds(60), trace.GraceDeadline);
    }

    [Fact]
    public async Task ConfirmMatchPresence_DuringRetryTurn_ReportsConfirmationInTheDelta()
    {
        MatchSyncUpdate update = await ReadRetryConfirmationAsync();

        Assert.Equal(MatchBoardActionKind.PresenceConfirmed, update.RecentMoves?.Last().ActionKind);
    }

    [Fact]
    public async Task ConfirmMatchPresence_DuringRetryTurn_DoesNotReplaceTheTurnGroup()
    {
        MatchSyncUpdate update = await ReadRetryConfirmationAsync();

        Assert.Null(update.Turn);
    }

    private static async Task<MatchSyncUpdate> ReadRetryConfirmationAsync()
    {
        MatchClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        using DuplexChannelFactory<ILobbyService> channels =
            server.CreateDuplexFactory<ILobbyService>(new LobbyCallback());
        Player[] players =
        [
            new(server.RegisterPlayer(), channels.CreateChannel()),
            new(server.Guests.Create(), channels.CreateChannel())
        ];
        try
        {
            return ConfirmDuringRetryTurn(server, players, clock);
        }
        finally
        {
            foreach (Player player in players)
            {
                ((IClientChannel)player.Channel).Abort();
            }

            channels.Abort();
        }
    }

    private static MatchSyncUpdate ConfirmDuringRetryTurn(LobbyHarness server, Player[] players, MatchClock clock)
    {
        string code = StartMatch(players);
        Player host = players[0];
        MatchObservation started = host.Channel.ReadBoard(code, host.Session.Token);
        Player opener = players.Single(player => player.Session.PlayerId == started.CurrentTurnPlayerId);
        LobbyService lobbies = server.Services.GetRequiredService<LobbyService>();
        clock.Set(TestValue.Require(started.TurnDeadlineUtc));
        lobbies.ProcessExpiredMatchTurns();
        clock.Set(clock.GetUtcNow().AddSeconds(45));
        lobbies.ProcessExpiredMatchTurns();
        MatchRead retry = opener.Channel.ReadMatch(code, opener.Session.Token);
        opener.Channel.ConfirmMatchPresence(new MatchPresenceRequest
        {
            LobbyCode = code, MatchId = started.MatchId, SessionToken = opener.Session.Token
        });

        return opener.Channel.GetMatchUpdate(new MatchSyncRequest
        {
            LobbyCode = code, MatchId = started.MatchId, SessionToken = opener.Session.Token, Known = retry.Cursor
        });
    }

    [Theory]
    [InlineData(-1L, true)]
    [InlineData(0L, false)]
    [InlineData(1L, false)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_KeepsSameMatch(long offset, bool canReconnect)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect);

        Assert.Equal(trace.Started.MatchId, trace.After.MatchId);
    }

    [Theory]
    [InlineData(-1L, true)]
    [InlineData(0L, false)]
    [InlineData(1L, false)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_LeavesMatchRunning(long offset, bool canReconnect)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect);

        Assert.Equal(MatchEndReason.None, trace.After.EndReason);
    }

    [Theory]
    [InlineData(-1L, true)]
    [InlineData(0L, false)]
    [InlineData(1L, false)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ExpelsOnlyAfterGracePeriod(long offset, bool canReconnect)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect);

        Assert.Equal(!canReconnect, trace.After.ExpelledPlayerIds.Contains(trace.PlayerId));
    }

    [Theory]
    [InlineData(-1L, true)]
    [InlineData(0L, false)]
    [InlineData(1L, false)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_KeepsEligiblePlayers(long offset, bool canReconnect)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect);

        Assert.Equal(canReconnect ? 3 : 2, trace.After.Players.Count);
    }

    [Fact]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ReturnsOriginalRoom()
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(-1, canReconnect: true);

        Assert.Equal(trace.Request.LobbyCode, TestValue.Require(trace.Accepted).LobbyCode);
    }

    [Fact]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ReturnsOwnersHand()
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(-1, canReconnect: true);

        Assert.Equal(trace.Original.PlayerId, TestValue.Require(trace.Accepted).Hand.PlayerId);
    }

    [Fact]
    public async Task ReconnectMatch_DisconnectedDuringTurn_RestoresOriginalCards()
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(-1, canReconnect: true);

        Assert.Equal(trace.Original.Cards, TestValue.Require(trace.Accepted).Hand.Cards);
    }

    [Fact]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ConfirmsCurrentRevision()
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(-1, canReconnect: true);
        AcceptedConnection confirmed = TestValue.Require(trace.Accepted);

        Assert.Equal(confirmed.Receipt.Revision, confirmed.Board.Revision);
    }

    [Fact]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ConfirmsReceiptMatch()
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(-1, canReconnect: true);
        AcceptedConnection confirmed = TestValue.Require(trace.Accepted);

        Assert.Equal(confirmed.Receipt.MatchId, confirmed.Board.MatchId);
    }

    [Fact]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ConfirmsOriginalMatch()
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(-1, canReconnect: true);

        Assert.Equal(trace.Request.MatchId, TestValue.Require(trace.Accepted).Board.MatchId);
    }

    [Fact]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ClearsPresenceDeadline()
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(-1, canReconnect: true);

        Assert.DoesNotContain(trace.Original.PlayerId,
            TestValue.Require(trace.Accepted).Board.PresenceDeadlinesUtc.Keys);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_RejectsWithServiceFault(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.IsType<FaultException<ServiceFault>>(trace.Denied);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ReturnsMissingLobbyCode(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Equal(ServiceErrorCodes.LobbyNotFound, Fault(trace.Denied)?.ErrorCode);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ReturnsMissingLobbyMessage(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Equal(ServiceMessageKeys.LobbyNotFound, Fault(trace.Denied)?.MessageKey);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_RejectsNormalJoinWithServiceFault(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.IsType<FaultException<ServiceFault>>(trace.Join);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_RejectsNormalJoinAfterStart(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Equal(ServiceErrorCodes.LobbyAlreadyStarted, Fault(trace.Join)?.ErrorCode);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_RecordsExpiredTurn(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Equal(MatchBoardActionKind.TurnExpired, trace.After.RecentMoves.Last().ActionKind);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ReturnsOriginalRoomToSpectator(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Equal(trace.Request.LobbyCode, TestValue.Require(trace.Expelled).LobbyCode);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ReturnsOriginalMatchToSpectator(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Equal(trace.Request.MatchId, TestValue.Require(trace.Expelled).Board.MatchId);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_MarksSpectatorInactive(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Contains(trace.PlayerId, TestValue.Require(trace.Expelled).Board.InactivePlayerIds);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_OmitsSpectatorFromActivePlayers(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.DoesNotContain(TestValue.Require(trace.Expelled).Board.Players,
            player => player.PlayerId == trace.PlayerId);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_ClearsSpectatorPrivateCards(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Empty(TestValue.Require(trace.Expelled).Hand.Cards);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_SynchronizesSpectatorToOriginalMatch(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Equal(trace.Request.MatchId, TestValue.Require(trace.Expelled).Synced.Board.MatchId);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_SynchronizesInactiveSpectator(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Contains(trace.PlayerId, TestValue.Require(trace.Expelled).Synced.Board.InactivePlayerIds);
    }

    [Theory]
    [InlineData(0L)]
    [InlineData(1L)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_OmitsSpectatorHandFromSynchronization(long offset)
    {
        DeadlineObservation trace = await ReadGraceDeadlineAsync(offset, canReconnect: false);

        Assert.Null(TestValue.Require(trace.Expelled).Synced.Hand);
    }

    private static async Task<DeadlineObservation> ReadGraceDeadlineAsync(long offset, bool canReconnect)
    {
        MatchClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        using DuplexChannelFactory<ILobbyService> channels =
            server.CreateDuplexFactory<ILobbyService>(new LobbyCallback());
        Player[] players = Enumerable.Range(0, 3)
            .Select(index => new Player(index == 0 ? server.RegisterPlayer() : server.Guests.Create(),
                channels.CreateChannel())).ToArray();

        try
        {
            string code = StartMatch(players);
            MatchObservation started = players[0].Channel.ReadBoard(code, players[0].Session.Token);
            Player target = players.Single(player => player.Session.PlayerId == started.CurrentTurnPlayerId);
            Player observer = players.First(player => player != target);
            MatchPrivateHand original = target.Channel.GetMatchPrivateHand(code, target.Session.Token);
            ((IClientChannel)target.Channel).Abort();
            await WaitForDisconnectAsync(observer, code, target.Session.PlayerId);

            LobbyService lobby = server.Services.GetRequiredService<LobbyService>();
            DateTimeOffset turnDeadline = TestValue.Require(started.TurnDeadlineUtc);
            clock.Set(turnDeadline.AddTicks(-1));
            lobby.ProcessExpiredMatchTurns();
            long beforeDeadline = observer.Channel.ReadBoard(code, observer.Session.Token).Revision;

            clock.Set(turnDeadline);
            lobby.ProcessExpiredMatchTurns();
            MatchObservation skipped = observer.Channel.ReadBoard(code, observer.Session.Token);
            DateTimeOffset graceDeadline = skipped.PresenceDeadlinesUtc[target.Session.PlayerId];
            clock.Set(graceDeadline.AddTicks(offset));
            ILobbyService reconnecting = channels.CreateChannel();
            try
            {
                MatchPresenceRequest request = new()
                {
                    LobbyCode = code, MatchId = started.MatchId, SessionToken = target.Session.Token
                };
                AcceptedConnection? accepted = canReconnect ? ReadAccepted(reconnecting, request) : null;
                Exception? denied = canReconnect ? null : Record.Exception(() => reconnecting.ReconnectMatch(request));
                Exception? join = canReconnect ? null : Record.Exception(() =>
                    reconnecting.JoinLobby(request.LobbyCode, request.SessionToken));

                clock.Set(graceDeadline.AddTicks(Math.Max(offset, 0)));
                lobby.ProcessExpiredMatchTurns();
                MatchObservation after = observer.Channel.ReadBoard(code, observer.Session.Token);
                ExpelledConnection? expelled = canReconnect ? null : ReadExpelled(reconnecting, request,
                    target.Session.PlayerId);
                return new DeadlineObservation
                {
                    Started = started,
                    BeforeDeadline = beforeDeadline,
                    Skipped = skipped,
                    GraceDeadline = graceDeadline,
                    PlayerId = target.Session.PlayerId,
                    After = after,
                    Original = original,
                    Request = request,
                    Accepted = accepted,
                    Denied = denied,
                    Join = join,
                    Expelled = expelled
                };
            }
            finally
            {
                ((IClientChannel)reconnecting).Abort();
            }
        }
        finally
        {
            foreach (Player player in players)
            {
                ((IClientChannel)player.Channel).Abort();
            }

            channels.Abort();
        }
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_KeepsOriginalCursorRevision()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.Equal(trace.Previous.Board.Revision, trace.Update.BaseRevision);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_IncludesVoteRevision()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.Equal(trace.Vote.Revision, trace.Update.Revision);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_IncludesAccumulatedRevisions()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.True(trace.Update.Revision >= trace.Previous.Board.Revision + 5);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_KeepsOriginalCursorInstance()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.Equal(TestValue.Require(trace.Previous.Cursor).Instance, trace.Update.Cursor?.Instance);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_IncludesRecentMoves()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.NotNull(trace.Update.RecentMoves);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_IncludesTurnChanges()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.NotNull(trace.Update.Turn);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_IncludesOneExpulsionVote()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.Single(trace.Received.Board.ExpulsionVotes);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_IncludesVoteAgainstDisconnectedPlayer()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.Equal(trace.PlayerId, trace.Received.Board.ExpulsionVotes.First().TargetPlayerId);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_OmitsUnchangedRounds()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.Null(trace.Update.Rounds);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_IncludesPrivateHand()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.NotNull(trace.Update.Hand);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_IncludesOnlyOwnHand()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.Equal(trace.PlayerId, trace.Update.Hand?.PlayerId);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_KeepsOriginalCards()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.Equal(TestValue.Require(trace.Previous.Hand).Cards, TestValue.Require(trace.Received.Hand).Cards);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_KeepsRecyclesRemaining()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.Equal(TestValue.Require(trace.Previous.Hand).RecyclesRemaining, trace.Received.Hand?.RecyclesRemaining);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_KeepsInversionAvailability()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        bool wasInversionAvailable = TestValue.Require(trace.Previous.Hand).IsInversionAvailable;
        Assert.Equal(wasInversionAvailable, trace.Received.Hand?.IsInversionAvailable);
    }

    [Fact]
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_StartsARealMatch()
    {
        ResumedConnection trace = await ReadResumedMatchAsync();

        Assert.NotEqual(Guid.Empty, trace.Previous.Board.MatchId);
    }

    private static async Task<ResumedConnection> ReadResumedMatchAsync()
    {
        MatchClock clock = new();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        using DuplexChannelFactory<ILobbyService> channels =
            server.CreateDuplexFactory<ILobbyService>(new LobbyCallback());
        Player[] players = Enumerable.Range(0, 6)
            .Select(index => new Player(index == 0 ? server.RegisterPlayer() : server.Guests.Create(),
                channels.CreateChannel())).ToArray();
        ILobbyService? resumedChannel = null;
        try
        {
            string code = StartMatch(players);
            MatchObservation started = players[0].Channel.ReadBoard(code, players[0].Session.Token);
            Player target = players.Single(player => player.Session.PlayerId == started.CurrentTurnPlayerId);
            Player observer = players.First(player => player != target);
            MatchRead previous = target.Channel.ReadMatch(code, target.Session.Token);
            ((IClientChannel)target.Channel).Abort();
            await WaitForDisconnectAsync(observer, code, target.Session.PlayerId);

            clock.Set(TestValue.Require(started.TurnDeadlineUtc));
            server.Services.GetRequiredService<LobbyService>().ProcessExpiredMatchTurns();
            MatchObservation board = PlayWhileAway(players, observer, code);
            MatchActionReceipt vote = observer.Channel.VoteToExpelMatchPlayer(new MatchExpulsionVoteRequest
            {
                LobbyCode = code, SessionToken = observer.Session.Token, MatchId = started.MatchId,
                TargetPlayerId = target.Session.PlayerId, ExpectedVotingRevision = board.VotingRevision
            });
            resumedChannel = channels.CreateChannel();

            return ReadResumedGroups(resumedChannel, (code, target.Session, vote), previous);
        }
        finally
        {
            (resumedChannel as IClientChannel)?.Abort();
            foreach (Player player in players)
            {
                ((IClientChannel)player.Channel).Abort();
            }

            channels.Abort();
        }
    }

    private static MatchObservation PlayWhileAway(IReadOnlyList<Player> players, Player observer, string code)
    {
        MatchObservation board = observer.Channel.ReadBoard(code, observer.Session.Token);
        for (int turn = 0; turn < 3; turn++)
        {
            Player active = players.Single(player => player.Session.PlayerId == board.CurrentTurnPlayerId);
            PlayAvailableAction(active, board, code);
            board = observer.Channel.ReadBoard(code, observer.Session.Token);
        }

        return board;
    }

    private static void PlayAvailableAction(Player active, MatchObservation board, string code)
    {
        string token = active.Session.Token;
        MatchPrivateHand hand = active.Channel.GetMatchPrivateHand(code, token);
        var legal = (from pile in board.Piles
                     from card in hand.Cards
                     where pile.TopCardNumber is int top && MatchPlacementRules.IsValid(top, card)
                     select (pile.Position, Card: card)).FirstOrDefault();
        if (legal.Position > 0)
        {
            active.Channel.PlaceMatchCard(new MatchPlaceRequest
            {
                LobbyCode = code, SessionToken = token, ExpectedRevision = board.Revision,
                PilePosition = legal.Position, CardNumber = legal.Card
            });
        }
        else
        {
            active.Channel.DismantleMatchTower(new MatchDismantleRequest
            {
                LobbyCode = code, SessionToken = token, ExpectedRevision = board.Revision,
                PilePosition = board.Piles.First(pile => pile.TopCardNumber.HasValue).Position
            });
        }
    }

    private static ResumedConnection ReadResumedGroups(ILobbyService channel,
        (string Code, AuthenticatedSession Player, MatchActionReceipt Vote) access, MatchRead previous)
    {
        Guid matchId = previous.Board.MatchId;
        channel.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = access.Code, MatchId = matchId, SessionToken = access.Player.Token
        });
        MatchSyncUpdate update = channel.GetMatchUpdate(new MatchSyncRequest
        {
            LobbyCode = access.Code, MatchId = matchId, SessionToken = access.Player.Token,
            Known = previous.Cursor
        });
        MatchRead received = MatchReads.Apply(update, previous, access.Player.PlayerId);

        return new ResumedConnection
        {
            PlayerId = access.Player.PlayerId,
            Previous = previous,
            Vote = access.Vote,
            Update = update,
            Received = received
        };
    }

    private sealed record ResumedConnection
    {
        public required Guid PlayerId { get; init; }
        public required MatchRead Previous { get; init; }
        public required MatchActionReceipt Vote { get; init; }
        public required MatchSyncUpdate Update { get; init; }
        public required MatchRead Received { get; init; }
    }

    private static AcceptedConnection ReadAccepted(ILobbyService channel, MatchPresenceRequest request)
    {
        string code = channel.ReconnectMatch(request).LobbyCode;
        MatchPrivateHand hand = channel.GetMatchPrivateHand(request.LobbyCode, request.SessionToken);
        MatchActionReceipt receipt = channel.ConfirmMatchPresence(request);
        MatchObservation board = channel.ReadBoard(request.LobbyCode, request.SessionToken);
        return new AcceptedConnection
        {
            LobbyCode = code,
            Hand = hand,
            Receipt = receipt,
            Board = board
        };
    }

    private static ServiceFault? Fault(Exception? exception)
    {
        return (exception as FaultException<ServiceFault>)?.Detail;
    }

    private static ExpelledConnection ReadExpelled(ILobbyService channel, MatchPresenceRequest request, Guid playerId)
    {
        string code = channel.ReconnectMatch(request).LobbyCode;
        MatchObservation board = channel.ReadBoard(request.LobbyCode, request.SessionToken);
        MatchPrivateHand hand = channel.GetMatchPrivateHand(request.LobbyCode, request.SessionToken);
        MatchSyncUpdate update = channel.GetMatchUpdate(new MatchSyncRequest
        {
            MatchId = request.MatchId,
            LobbyCode = request.LobbyCode,
            SessionToken = request.SessionToken
        });
        return new ExpelledConnection
        {
            LobbyCode = code,
            Board = board,
            Hand = hand,
            Synced = MatchReads.Apply(update, null, playerId)
        };
    }

    private sealed record DeadlineObservation
    {
        public required MatchObservation Started { get; init; }
        public required long BeforeDeadline { get; init; }
        public required MatchObservation Skipped { get; init; }
        public required DateTimeOffset GraceDeadline { get; init; }
        public required Guid PlayerId { get; init; }
        public required MatchObservation After { get; init; }
        public required MatchPrivateHand Original { get; init; }
        public required MatchPresenceRequest Request { get; init; }
        public required AcceptedConnection? Accepted { get; init; }
        public required Exception? Denied { get; init; }
        public required Exception? Join { get; init; }
        public required ExpelledConnection? Expelled { get; init; }
    }

    private sealed record AcceptedConnection
    {
        public required string LobbyCode { get; init; }
        public required MatchPrivateHand Hand { get; init; }
        public required MatchActionReceipt Receipt { get; init; }
        public required MatchObservation Board { get; init; }
    }

    private sealed record ExpelledConnection
    {
        public required string LobbyCode { get; init; }
        public required MatchObservation Board { get; init; }
        public required MatchPrivateHand Hand { get; init; }
        public required MatchRead Synced { get; init; }
    }

    private static string StartMatch(Player[] players)
    {
        Player host = players[0];
        string code = host.Channel.CreateLobby(true, players.Length, host.Session.Token);
        foreach (Player player in players.Skip(1))
        {
            player.Channel.JoinLobby(code, player.Session.Token);
        }

        foreach (Player player in players)
        {
            player.Channel.SetReady(code, true, player.Session.Token);
        }

        host.Channel.StartMatch(code, host.Session.Token);
        return code;
    }

    private static async Task WaitForDisconnectAsync(Player observer, string code, Guid playerId)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        while (!observer.Channel.GetPreparation(code, observer.Session.Token).DisconnectedPlayerIds.Contains(playerId))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
        }
    }

    private sealed record Player(AuthenticatedSession Session, ILobbyService Channel);

    private sealed class MatchClock : TimeProvider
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

    private sealed class LobbyCallback : ILobbyCallback
    {
        public void Notify(LobbyNotification notification)
        {
        }
    }
}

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

public sealed class MatchReconnectDeadlineNetTcpTests
{
    [Theory]
    [InlineData(-1L, true)]
    [InlineData(0L, false)]
    [InlineData(1L, false)]
    public async Task ReconnectMatch_DisconnectedDuringTurn_EnforcesGraceDeadline(long offset, bool canReconnect)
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
            Assert.Equal(started.Revision, observer.Channel.ReadBoard(code, observer.Session.Token).Revision);

            clock.Set(turnDeadline);
            lobby.ProcessExpiredMatchTurns();
            MatchObservation skipped = observer.Channel.ReadBoard(code, observer.Session.Token);
            Assert.Equal(MatchBoardActionKind.TurnSkipped, skipped.RecentMoves.Last().ActionKind);
            Assert.NotEqual(target.Session.PlayerId, skipped.CurrentTurnPlayerId);
            DateTimeOffset graceDeadline = skipped.PresenceDeadlinesUtc[target.Session.PlayerId];
            Assert.Equal(turnDeadline.AddSeconds(30), graceDeadline);
            clock.Set(graceDeadline.AddTicks(offset));
            ILobbyService reconnecting = channels.CreateChannel();
            try
            {
                MatchPresenceRequest request = new()
                {
                    LobbyCode = code, MatchId = started.MatchId, SessionToken = target.Session.Token
                };
                if (canReconnect)
                {
                    VerifyAccepted(reconnecting, request, original);
                }
                else
                {
                    VerifyRejected(reconnecting, request);
                }

                clock.Set(graceDeadline.AddTicks(Math.Max(offset, 0)));
                lobby.ProcessExpiredMatchTurns();
                MatchObservation after = observer.Channel.ReadBoard(code, observer.Session.Token);
                Assert.Equal(started.MatchId, after.MatchId);
                Assert.Equal(MatchEndReason.None, after.EndReason);
                Assert.Equal(!canReconnect, after.ExpelledPlayerIds.Contains(target.Session.PlayerId));
                Assert.Equal(canReconnect ? 3 : 2, after.Players.Count);
                if (!canReconnect)
                {
                    Assert.Equal(MatchBoardActionKind.TurnExpired, after.RecentMoves.Last().ActionKind);
                    VerifyExpelled(reconnecting, request, target.Session.PlayerId);
                }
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
    public async Task ReconnectMatch_SeveralTurnsAndVoteWhileAway_UsesPreviousCursor()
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

            VerifyResumedGroups(resumedChannel, (code, target.Session, vote), previous);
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

    private static void VerifyResumedGroups(ILobbyService channel,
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

        Assert.Equal(previous.Board.Revision, update.BaseRevision);
        Assert.Equal(access.Vote.Revision, update.Revision);
        Assert.True(update.Revision >= previous.Board.Revision + 5);
        Assert.Equal(TestValue.Require(previous.Cursor).Instance, TestValue.Require(update.Cursor).Instance);
        Assert.NotNull(update.RecentMoves);
        Assert.NotNull(update.Turn);
        Assert.Equal(access.Player.PlayerId, Assert.Single(received.Board.ExpulsionVotes).TargetPlayerId);
        Assert.Null(update.Rounds);
        Assert.NotNull(update.Hand);
        Assert.Equal(access.Player.PlayerId, update.Hand.PlayerId);
        Assert.Equal(TestValue.Require(previous.Hand).Cards, TestValue.Require(received.Hand).Cards);
        Assert.Equal(TestValue.Require(previous.Hand).RecyclesRemaining, TestValue.Require(
            received.Hand).RecyclesRemaining);
        Assert.Equal(TestValue.Require(previous.Hand).IsInversionAvailable, TestValue.Require(
            received.Hand).IsInversionAvailable);
    }

    private static void VerifyAccepted(ILobbyService channel, MatchPresenceRequest request, MatchPrivateHand original)
    {
        Assert.Equal(request.LobbyCode, channel.ReconnectMatch(request).LobbyCode);
        MatchPrivateHand resumed = channel.GetMatchPrivateHand(request.LobbyCode, request.SessionToken);
        Assert.Equal(original.PlayerId, resumed.PlayerId);
        Assert.Equal(original.Cards, resumed.Cards);
        MatchActionReceipt receipt = channel.ConfirmMatchPresence(request);
        MatchObservation confirmed = channel.ReadBoard(request.LobbyCode, request.SessionToken);
        Assert.Equal(receipt.Revision, confirmed.Revision);
        Assert.Equal(receipt.MatchId, confirmed.MatchId);
        Assert.Equal(request.MatchId, confirmed.MatchId);
        Assert.DoesNotContain(original.PlayerId, confirmed.PresenceDeadlinesUtc.Keys);
    }

    private static void VerifyRejected(ILobbyService channel, MatchPresenceRequest request)
    {
        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => channel.ReconnectMatch(request));
        Assert.Equal(ServiceErrorCodes.LobbyNotFound, fault.Detail.ErrorCode);
        Assert.Equal(ServiceMessageKeys.LobbyNotFound, fault.Detail.MessageKey);

        FaultException<ServiceFault> joinFault = Assert.Throws<FaultException<ServiceFault>>(
            () => channel.JoinLobby(request.LobbyCode, request.SessionToken));
        Assert.Equal(ServiceErrorCodes.LobbyAlreadyStarted, joinFault.Detail.ErrorCode);
    }

    private static void VerifyExpelled(ILobbyService channel, MatchPresenceRequest request, Guid playerId)
    {
        Assert.Equal(request.LobbyCode, channel.ReconnectMatch(request).LobbyCode);
        MatchObservation board = channel.ReadBoard(request.LobbyCode, request.SessionToken);
        MatchPrivateHand hand = channel.GetMatchPrivateHand(request.LobbyCode, request.SessionToken);
        Assert.Equal(request.MatchId, board.MatchId);
        Assert.Contains(playerId, board.InactivePlayerIds);
        Assert.DoesNotContain(board.Players, player => player.PlayerId == playerId);
        Assert.Empty(hand.Cards);

        MatchSyncUpdate update = channel.GetMatchUpdate(new MatchSyncRequest
        {
            MatchId = request.MatchId,
            LobbyCode = request.LobbyCode,
            SessionToken = request.SessionToken
        });
        MatchRead synced = MatchReads.Apply(update, null, playerId);
        Assert.Equal(request.MatchId, synced.Board.MatchId);
        Assert.Contains(playerId, synced.Board.InactivePlayerIds);
        Assert.Null(synced.Hand);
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

        Assert.NotEqual(Guid.Empty, host.Channel.StartMatch(code, host.Session.Token).MatchId);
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

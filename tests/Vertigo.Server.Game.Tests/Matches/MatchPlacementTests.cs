using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchPlacementTests
{
    private static (InMemoryMatchSessionStarter Game, Guid MatchId, Guid Host, Guid Other) Create()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = host,
            PlayerIds = new[] { host, other }
        };
        return (game, game.StartObserved(request).MatchId, host, other);
    }

    [Fact]
    public void Start_FoundationsAndHands_UseDistinctModules()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        var host = state.Game.GetPrivateHand(state.MatchId, state.Host);
        var other = state.Game.GetPrivateHand(state.MatchId, state.Other);
        int[] foundations = TestValue.Require(board).Piles.Select(pile => TestValue.Require(pile.TopCardNumber))
            .ToArray();
        Assert.Single(foundations);
        Assert.Equal(10, TestValue.Require(host).Cards.Count);
        Assert.Equal(10, TestValue.Require(other).Cards.Count);
        Assert.Equal(21, foundations.Concat(TestValue.Require(host).Cards).Concat(TestValue.Require(other).Cards)
            .Distinct().Count());
        Assert.All(TestValue.Require(board).Piles, pile => Assert.Equal(1, pile.CardCount));
    }

    [Fact]
    public void TryPlace_OtherPlayerTurn_DoesNotMutateBoard()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        var move = new MatchPlacement(hand.Cards[0], 1, board.Revision);
        Assert.Equal(MatchPlacementResult.NotYourTurn,
            state.Game.TryPlace(state.MatchId, waitingPlayer, move));
        AssertPlacementStateUnchanged(state.Game, board, hand);
    }

    [Fact]
    public void TryPlace_ForgedCard_DoesNotMutateBoard()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand other = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        MatchPrivateHand activeHand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId,
            board.CurrentTurnPlayerId));
        var move = new MatchPlacement(other.Cards[0], 1, board.Revision);
        Assert.Equal(MatchPlacementResult.CardNotOwned,
            state.Game.TryPlace(state.MatchId, board.CurrentTurnPlayerId, move));
        AssertPlacementStateUnchanged(state.Game, board, activeHand);
    }

    [Theory]
    [InlineData(MatchLifecycleStatus.Suspended)]
    [InlineData(MatchLifecycleStatus.Finished)]
    [InlineData(MatchLifecycleStatus.Cancelled)]
    public void TryPlace_InactiveMatchWithStaleRevision_ReturnsUnavailableWithoutMutatingState(
        MatchLifecycleStatus status)
    {
        var (game, matchId, host, other) = Create();
        bool changed = status switch
        {
            MatchLifecycleStatus.Suspended => game.TryDisconnect(matchId, host) && game.TryDisconnect(matchId, other),
            MatchLifecycleStatus.Finished => game.TryFinish(matchId),
            MatchLifecycleStatus.Cancelled => game.TryCancel(matchId),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };
        Assert.True(changed);
        Assert.Equal(status, game.ReadLifecycle(matchId)?.Status);

        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        MatchPlacementResult result = game.TryPlace(matchId, playerId, move);

        Assert.Equal(MatchPlacementResult.MatchUnavailable, result);
        AssertPlacementStateUnchanged(game, board, hand);
        Assert.Equal(status, game.ReadLifecycle(matchId)?.Status);
    }

    [Fact]
    public void TryPlace_StaleRevisionOutsideTurn_ReturnsStaleRevisionWithoutMutatingState()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, waitingPlayer));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        MatchPlacementResult result = game.TryPlace(matchId, waitingPlayer, move);

        Assert.Equal(MatchPlacementResult.StaleRevision, result);
        AssertPlacementStateUnchanged(game, board, hand);
    }

    [Fact]
    public void TryPlace_UnstablePlacement_RejectsWithoutMutatingState()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement invalidPlacement = (from pile in board.Piles
                                from card in hand.Cards
                                where card - TestValue.Require(pile.TopCardNumber) is < 1 or > 10
                                select new MatchPlacement(card, pile.Position, board.Revision)).First();

        MatchPlacementResult result = game.TryPlace(matchId, playerId, invalidPlacement);

        Assert.Equal(MatchPlacementResult.InvalidPlacement, result);
        AssertPlacementStateUnchanged(game, board, hand);
    }

    [Fact]
    public void TryPlace_ValidCard_ConsumesItAndAdvancesTurn()
    {
        const int MaximumAttempts = 100;
        bool verified = false;
        for (int attempt = 0; attempt < MaximumAttempts && !verified; attempt++)
        {
            var state = Create();
            var board = state.Game.ReadBoard(state.MatchId);
            Guid openingPlayer = TestValue.Require(board).CurrentTurnPlayerId;
            Guid waitingPlayer = TestValue.Require(board).Players.Single(player => player.PlayerId
                != openingPlayer).PlayerId;
            MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, openingPlayer));
            var match = (from card in hand.Cards
                         from pile in TestValue.Require(board).Piles
                         where MatchPlacementRules.IsValid(TestValue.Require(pile.TopCardNumber), card)
                         select (card, pile.Position)).FirstOrDefault();
            if (match.card == 0)
            {
                continue;
            }
            var move = new MatchPlacement(match.card, match.Position, TestValue.Require(board).Revision);
            Assert.Equal(MatchPlacementResult.Applied,
                state.Game.TryPlace(state.MatchId, openingPlayer, move));
            MatchObservation next = TestValue.Require(state.Game.ReadBoard(state.MatchId));
            Assert.Equal(TestValue.Require(board).Revision + 1, next.Revision);
            Assert.Equal(waitingPlayer, next.CurrentTurnPlayerId);
            Assert.Equal(match.card, next.Piles[match.Position - 1].TopCardNumber);
            Assert.Equal(TestValue.Require(board).Piles[match.Position - 1].CardCount + 1, next.Piles[match.Position
                - 1].CardCount);
            MatchPrivateHand afterMove = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, openingPlayer));
            Assert.Equal(hand.Cards.Where(card => card != match.card), afterMove.Cards);
            Assert.Equal(MatchPlacementResult.StaleRevision,
                state.Game.TryPlace(state.MatchId, openingPlayer, move));
            AssertPlacementStateUnchanged(state.Game, next, afterMove);
            verified = true;
        }

        Assert.True(verified, "No playable test board was generated.");
    }

    [Fact]
    public void TryPlace_UnknownPile_IsRejected()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        Guid openingPlayer = TestValue.Require(board).CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, openingPlayer));
        Assert.Equal(MatchPlacementResult.InvalidPile,
            state.Game.TryPlace(state.MatchId, openingPlayer, new MatchPlacement(hand.Cards[0], 5,
                TestValue.Require(board).Revision)));
        AssertPlacementStateUnchanged(state.Game, TestValue.Require(board), hand);
    }

    private static void AssertPlacementStateUnchanged(
        InMemoryMatchSessionStarter game, MatchObservation expectedBoard, MatchPrivateHand expectedHand)
    {
        MatchObservation board = TestValue.Require(game.ReadBoard(expectedBoard.MatchId));
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(expectedBoard.MatchId, expectedHand.PlayerId));

        Assert.Equal(expectedBoard.Revision, board.Revision);
        Assert.Equal(expectedBoard.CurrentTurnPlayerId, board.CurrentTurnPlayerId);
        Assert.Equal(expectedBoard.RoundNumber, board.RoundNumber);
        Assert.Equal(
            expectedBoard.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)),
            board.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)));
        Assert.Equal(expectedHand.Cards, hand.Cards);
    }
}

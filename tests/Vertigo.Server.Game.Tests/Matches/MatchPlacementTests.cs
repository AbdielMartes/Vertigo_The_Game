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
    public void Start_FoundationsAndHands_HasOneFoundations()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        _ = state.Game.GetPrivateHand(state.MatchId, state.Host);
        _ = state.Game.GetPrivateHand(state.MatchId, state.Other);
        int[] foundations = TestValue.Require(board).Piles.Select(pile => TestValue.Require(pile.TopCardNumber))
            .ToArray();

        Assert.Single(foundations);
    }

    [Fact]
    public void Start_FoundationsAndHands_MatchesCards()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        var host = state.Game.GetPrivateHand(state.MatchId, state.Host);
        _ = state.Game.GetPrivateHand(state.MatchId, state.Other);
        _ = TestValue.Require(board).Piles.Select(pile => TestValue.Require(pile.TopCardNumber))
            .ToArray();

        Assert.Equal(10, TestValue.Require(host).Cards.Count);
    }

    [Fact]
    public void Start_FoundationsAndHands_MatchesRequireCards()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        _ = state.Game.GetPrivateHand(state.MatchId, state.Host);
        var other = state.Game.GetPrivateHand(state.MatchId, state.Other);
        _ = TestValue.Require(board).Piles.Select(pile => TestValue.Require(pile.TopCardNumber))
            .ToArray();

        Assert.Equal(10, TestValue.Require(other).Cards.Count);
    }

    [Fact]
    public void Start_FoundationsAndHands_MatchesDistinct()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        var host = state.Game.GetPrivateHand(state.MatchId, state.Host);
        var other = state.Game.GetPrivateHand(state.MatchId, state.Other);
        int[] foundations = TestValue.Require(board).Piles.Select(pile => TestValue.Require(pile.TopCardNumber))
            .ToArray();

        Assert.Equal(21, foundations.Concat(TestValue.Require(host).Cards).Concat(TestValue.Require(other).Cards)
            .Distinct().Count());
    }

    [Fact]
    public void Start_FoundationsAndHands_ExcludesPiles()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        var host = state.Game.GetPrivateHand(state.MatchId, state.Host);
        var other = state.Game.GetPrivateHand(state.MatchId, state.Other);
        int[] foundations = TestValue.Require(board).Piles.Select(pile => TestValue.Require(pile.TopCardNumber))
            .ToArray();
        _ = foundations.Concat(TestValue.Require(host).Cards).Concat(TestValue.Require(other).Cards)
            .Distinct().Count();

        Assert.DoesNotContain(TestValue.Require(board).Piles, pile => pile.CardCount != 1);
    }

    [Fact]
    public void TryPlace_OtherPlayerTurn_MatchesTryPlace()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        var move = new MatchPlacement(hand.Cards[0], 1, board.Revision);

        Assert.Equal(MatchPlacementResult.NotYourTurn,
            state.Game.TryPlace(state.MatchId, waitingPlayer, move));
    }

    [Fact]
    public void TryPlace_OtherPlayerTurn_MatchesRevision()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        var move = new MatchPlacement(hand.Cards[0], 1, board.Revision);
        _ = state.Game.TryPlace(state.MatchId, waitingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.Revision, preservedBoard.Revision);
    }

    [Fact]
    public void TryPlace_OtherPlayerTurn_MatchesCurrentTurnPlayerId()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        var move = new MatchPlacement(hand.Cards[0], 1, board.Revision);
        _ = state.Game.TryPlace(state.MatchId, waitingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.CurrentTurnPlayerId, preservedBoard.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryPlace_OtherPlayerTurn_MatchesRoundNumber()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        var move = new MatchPlacement(hand.Cards[0], 1, board.Revision);
        _ = state.Game.TryPlace(state.MatchId, waitingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.RoundNumber, preservedBoard.RoundNumber);
    }

    [Fact]
    public void TryPlace_OtherPlayerTurn_MatchesPiles()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        var move = new MatchPlacement(hand.Cards[0], 1, board.Revision);
        _ = state.Game.TryPlace(state.MatchId, waitingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(
            board.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)),
            preservedBoard.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)));
    }

    [Fact]
    public void TryPlace_OtherPlayerTurn_MatchesCards()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        var move = new MatchPlacement(hand.Cards[0], 1, board.Revision);
        _ = state.Game.TryPlace(state.MatchId, waitingPlayer, move);
        _ = TestValue.Require(state.Game.ReadBoard(board.MatchId));
        MatchPrivateHand preservedHand = TestValue.Require(
            state.Game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(hand.Cards, preservedHand.Cards);
    }

    [Fact]
    public void TryPlace_ForgedCard_MatchesTryPlace()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand other = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        _ = TestValue.Require(state.Game.GetPrivateHand(state.MatchId,
            board.CurrentTurnPlayerId));
        var move = new MatchPlacement(other.Cards[0], 1, board.Revision);

        Assert.Equal(MatchPlacementResult.CardNotOwned,
            state.Game.TryPlace(state.MatchId, board.CurrentTurnPlayerId, move));
    }

    [Fact]
    public void TryPlace_ForgedCard_MatchesRevision()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand other = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        MatchPrivateHand activeHand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId,
            board.CurrentTurnPlayerId));
        var move = new MatchPlacement(other.Cards[0], 1, board.Revision);
        _ = state.Game.TryPlace(state.MatchId, board.CurrentTurnPlayerId, move);
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(board.MatchId, activeHand.PlayerId));

        Assert.Equal(board.Revision, preservedBoard.Revision);
    }

    [Fact]
    public void TryPlace_ForgedCard_MatchesCurrentTurnPlayerId()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand other = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        MatchPrivateHand activeHand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId,
            board.CurrentTurnPlayerId));
        var move = new MatchPlacement(other.Cards[0], 1, board.Revision);
        _ = state.Game.TryPlace(state.MatchId, board.CurrentTurnPlayerId, move);
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(board.MatchId, activeHand.PlayerId));

        Assert.Equal(board.CurrentTurnPlayerId, preservedBoard.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryPlace_ForgedCard_MatchesRoundNumber()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand other = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        MatchPrivateHand activeHand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId,
            board.CurrentTurnPlayerId));
        var move = new MatchPlacement(other.Cards[0], 1, board.Revision);
        _ = state.Game.TryPlace(state.MatchId, board.CurrentTurnPlayerId, move);
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(board.MatchId, activeHand.PlayerId));

        Assert.Equal(board.RoundNumber, preservedBoard.RoundNumber);
    }

    [Fact]
    public void TryPlace_ForgedCard_MatchesPiles()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand other = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        MatchPrivateHand activeHand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId,
            board.CurrentTurnPlayerId));
        var move = new MatchPlacement(other.Cards[0], 1, board.Revision);
        _ = state.Game.TryPlace(state.MatchId, board.CurrentTurnPlayerId, move);
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(board.MatchId, activeHand.PlayerId));

        Assert.Equal(
            board.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)),
            preservedBoard.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)));
    }

    [Fact]
    public void TryPlace_ForgedCard_MatchesCards()
    {
        var state = Create();
        MatchObservation board = TestValue.Require(state.Game.ReadBoard(state.MatchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand other = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, waitingPlayer));
        MatchPrivateHand activeHand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId,
            board.CurrentTurnPlayerId));
        var move = new MatchPlacement(other.Cards[0], 1, board.Revision);
        _ = state.Game.TryPlace(state.MatchId, board.CurrentTurnPlayerId, move);
        _ = TestValue.Require(state.Game.ReadBoard(board.MatchId));
        MatchPrivateHand preservedHand = TestValue.Require(
            state.Game.GetPrivateHand(board.MatchId, activeHand.PlayerId));

        Assert.Equal(activeHand.Cards, preservedHand.Cards);
    }

    [Theory]
    [InlineData(MatchLifecycleStatus.Suspended)]
    [InlineData(MatchLifecycleStatus.Finished)]
    [InlineData(MatchLifecycleStatus.Cancelled)]
    public void TryPlace_InactiveMatchWithStaleRevision_ConfirmsChanged(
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
    }

    [Theory]
    [InlineData(MatchLifecycleStatus.Suspended)]
    [InlineData(MatchLifecycleStatus.Finished)]
    [InlineData(MatchLifecycleStatus.Cancelled)]
    public void TryPlace_InactiveMatchWithStaleRevision_MatchesReadLifecycle(
        MatchLifecycleStatus status)
    {
        var (game, matchId, host, other) = Create();
        _ = status switch
        {
            MatchLifecycleStatus.Suspended => game.TryDisconnect(matchId, host) && game.TryDisconnect(matchId, other),
            MatchLifecycleStatus.Finished => game.TryFinish(matchId),
            MatchLifecycleStatus.Cancelled => game.TryCancel(matchId),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        Assert.Equal(status, game.ReadLifecycle(matchId)?.Status);
    }

    [Theory]
    [InlineData(MatchLifecycleStatus.Suspended)]
    [InlineData(MatchLifecycleStatus.Finished)]
    [InlineData(MatchLifecycleStatus.Cancelled)]
    public void TryPlace_InactiveMatchWithStaleRevision_MatchesResult(
        MatchLifecycleStatus status)
    {
        var (game, matchId, host, other) = Create();
        _ = status switch
        {
            MatchLifecycleStatus.Suspended => game.TryDisconnect(matchId, host) && game.TryDisconnect(matchId, other),
            MatchLifecycleStatus.Finished => game.TryFinish(matchId),
            MatchLifecycleStatus.Cancelled => game.TryCancel(matchId),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        MatchPlacementResult result = game.TryPlace(matchId, playerId, move);

        Assert.Equal(MatchPlacementResult.MatchUnavailable, result);
    }

    [Theory]
    [InlineData(MatchLifecycleStatus.Suspended)]
    [InlineData(MatchLifecycleStatus.Finished)]
    [InlineData(MatchLifecycleStatus.Cancelled)]
    public void TryPlace_InactiveMatchWithStaleRevision_MatchesRevision(
        MatchLifecycleStatus status)
    {
        var (game, matchId, host, other) = Create();
        _ = status switch
        {
            MatchLifecycleStatus.Suspended => game.TryDisconnect(matchId, host) && game.TryDisconnect(matchId, other),
            MatchLifecycleStatus.Finished => game.TryFinish(matchId),
            MatchLifecycleStatus.Cancelled => game.TryCancel(matchId),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, playerId, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.Revision, preservedBoard.Revision);
    }

    [Theory]
    [InlineData(MatchLifecycleStatus.Suspended)]
    [InlineData(MatchLifecycleStatus.Finished)]
    [InlineData(MatchLifecycleStatus.Cancelled)]
    public void TryPlace_InactiveMatchWithStaleRevision_MatchesCurrentTurnPlayerId(
        MatchLifecycleStatus status)
    {
        var (game, matchId, host, other) = Create();
        _ = status switch
        {
            MatchLifecycleStatus.Suspended => game.TryDisconnect(matchId, host) && game.TryDisconnect(matchId, other),
            MatchLifecycleStatus.Finished => game.TryFinish(matchId),
            MatchLifecycleStatus.Cancelled => game.TryCancel(matchId),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, playerId, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.CurrentTurnPlayerId, preservedBoard.CurrentTurnPlayerId);
    }

    [Theory]
    [InlineData(MatchLifecycleStatus.Suspended)]
    [InlineData(MatchLifecycleStatus.Finished)]
    [InlineData(MatchLifecycleStatus.Cancelled)]
    public void TryPlace_InactiveMatchWithStaleRevision_MatchesRoundNumber(
        MatchLifecycleStatus status)
    {
        var (game, matchId, host, other) = Create();
        _ = status switch
        {
            MatchLifecycleStatus.Suspended => game.TryDisconnect(matchId, host) && game.TryDisconnect(matchId, other),
            MatchLifecycleStatus.Finished => game.TryFinish(matchId),
            MatchLifecycleStatus.Cancelled => game.TryCancel(matchId),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, playerId, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.RoundNumber, preservedBoard.RoundNumber);
    }

    [Theory]
    [InlineData(MatchLifecycleStatus.Suspended)]
    [InlineData(MatchLifecycleStatus.Finished)]
    [InlineData(MatchLifecycleStatus.Cancelled)]
    public void TryPlace_InactiveMatchWithStaleRevision_MatchesPiles(
        MatchLifecycleStatus status)
    {
        var (game, matchId, host, other) = Create();
        _ = status switch
        {
            MatchLifecycleStatus.Suspended => game.TryDisconnect(matchId, host) && game.TryDisconnect(matchId, other),
            MatchLifecycleStatus.Finished => game.TryFinish(matchId),
            MatchLifecycleStatus.Cancelled => game.TryCancel(matchId),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, playerId, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(
            board.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)),
            preservedBoard.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)));
    }

    [Theory]
    [InlineData(MatchLifecycleStatus.Suspended)]
    [InlineData(MatchLifecycleStatus.Finished)]
    [InlineData(MatchLifecycleStatus.Cancelled)]
    public void TryPlace_InactiveMatchWithStaleRevision_MatchesCards(
        MatchLifecycleStatus status)
    {
        var (game, matchId, host, other) = Create();
        _ = status switch
        {
            MatchLifecycleStatus.Suspended => game.TryDisconnect(matchId, host) && game.TryDisconnect(matchId, other),
            MatchLifecycleStatus.Finished => game.TryFinish(matchId),
            MatchLifecycleStatus.Cancelled => game.TryCancel(matchId),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, playerId, move);
        _ = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchPrivateHand preservedHand = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(hand.Cards, preservedHand.Cards);
    }

    [Theory]
    [InlineData(MatchLifecycleStatus.Suspended)]
    [InlineData(MatchLifecycleStatus.Finished)]
    [InlineData(MatchLifecycleStatus.Cancelled)]
    public void TryPlace_InactiveMatchWithStaleRevision_MatchesGameReadLifecycle(
        MatchLifecycleStatus status)
    {
        var (game, matchId, host, other) = Create();
        _ = status switch
        {
            MatchLifecycleStatus.Suspended => game.TryDisconnect(matchId, host) && game.TryDisconnect(matchId, other),
            MatchLifecycleStatus.Finished => game.TryFinish(matchId),
            MatchLifecycleStatus.Cancelled => game.TryCancel(matchId),
            _ => throw new ArgumentOutOfRangeException(nameof(status))
        };

        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, playerId, move);
        _ = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(status, game.ReadLifecycle(matchId)?.Status);
    }

    [Fact]
    public void TryPlace_StaleRevisionOutsideTurn_MatchesResult()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, waitingPlayer));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        MatchPlacementResult result = game.TryPlace(matchId, waitingPlayer, move);

        Assert.Equal(MatchPlacementResult.StaleRevision, result);
    }

    [Fact]
    public void TryPlace_StaleRevisionOutsideTurn_MatchesRevision()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, waitingPlayer));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, waitingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.Revision, preservedBoard.Revision);
    }

    [Fact]
    public void TryPlace_StaleRevisionOutsideTurn_MatchesCurrentTurnPlayerId()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, waitingPlayer));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, waitingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.CurrentTurnPlayerId, preservedBoard.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryPlace_StaleRevisionOutsideTurn_MatchesRoundNumber()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, waitingPlayer));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, waitingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.RoundNumber, preservedBoard.RoundNumber);
    }

    [Fact]
    public void TryPlace_StaleRevisionOutsideTurn_MatchesPiles()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, waitingPlayer));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, waitingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(
            board.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)),
            preservedBoard.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)));
    }

    [Fact]
    public void TryPlace_StaleRevisionOutsideTurn_MatchesCards()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid waitingPlayer = board.Players.Single(player => player.PlayerId
            != board.CurrentTurnPlayerId).PlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, waitingPlayer));
        MatchPlacement move = new(hand.Cards[0], 1, board.Revision - 1);

        _ = game.TryPlace(matchId, waitingPlayer, move);
        _ = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchPrivateHand preservedHand = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(hand.Cards, preservedHand.Cards);
    }

    [Fact]
    public void TryPlace_UnstablePlacement_MatchesResult()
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
    }

    [Fact]
    public void TryPlace_UnstablePlacement_MatchesRevision()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement invalidPlacement = (from pile in board.Piles
                                from card in hand.Cards
                                where card - TestValue.Require(pile.TopCardNumber) is < 1 or > 10
                                select new MatchPlacement(card, pile.Position, board.Revision)).First();

        _ = game.TryPlace(matchId, playerId, invalidPlacement);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.Revision, preservedBoard.Revision);
    }

    [Fact]
    public void TryPlace_UnstablePlacement_MatchesCurrentTurnPlayerId()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement invalidPlacement = (from pile in board.Piles
                                from card in hand.Cards
                                where card - TestValue.Require(pile.TopCardNumber) is < 1 or > 10
                                select new MatchPlacement(card, pile.Position, board.Revision)).First();

        _ = game.TryPlace(matchId, playerId, invalidPlacement);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.CurrentTurnPlayerId, preservedBoard.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryPlace_UnstablePlacement_MatchesRoundNumber()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement invalidPlacement = (from pile in board.Piles
                                from card in hand.Cards
                                where card - TestValue.Require(pile.TopCardNumber) is < 1 or > 10
                                select new MatchPlacement(card, pile.Position, board.Revision)).First();

        _ = game.TryPlace(matchId, playerId, invalidPlacement);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(board.RoundNumber, preservedBoard.RoundNumber);
    }

    [Fact]
    public void TryPlace_UnstablePlacement_MatchesPiles()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement invalidPlacement = (from pile in board.Piles
                                from card in hand.Cards
                                where card - TestValue.Require(pile.TopCardNumber) is < 1 or > 10
                                select new MatchPlacement(card, pile.Position, board.Revision)).First();

        _ = game.TryPlace(matchId, playerId, invalidPlacement);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(
            board.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)),
            preservedBoard.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)));
    }

    [Fact]
    public void TryPlace_UnstablePlacement_MatchesCards()
    {
        var (game, matchId, _, _) = Create();
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        Guid playerId = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, playerId));
        MatchPlacement invalidPlacement = (from pile in board.Piles
                                from card in hand.Cards
                                where card - TestValue.Require(pile.TopCardNumber) is < 1 or > 10
                                select new MatchPlacement(card, pile.Position, board.Revision)).First();

        _ = game.TryPlace(matchId, playerId, invalidPlacement);
        _ = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchPrivateHand preservedHand = TestValue.Require(
            game.GetPrivateHand(board.MatchId, hand.PlayerId));

        Assert.Equal(hand.Cards, preservedHand.Cards);
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesResult()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        MatchPlacementResult result = game.TryPlace(board.MatchId, openingPlayer, move);

        Assert.Equal(MatchPlacementResult.Applied, result);
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesRevision()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation next = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(board.Revision + 1, next.Revision);
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesCurrentTurnPlayerId()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation next = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(waitingPlayer, next.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesTopCardNumber()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation next = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(move.CardNumber, next.Piles[move.PilePosition - 1].TopCardNumber);
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesCardCount()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation next = TestValue.Require(game.ReadBoard(board.MatchId));

        Assert.Equal(board.Piles[move.PilePosition - 1].CardCount + 1, next.Piles[move.PilePosition - 1].CardCount);
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesCards()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        _ = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchPrivateHand afterMove = TestValue.Require(game.GetPrivateHand(board.MatchId, openingPlayer));

        Assert.Equal(hand.Cards.Where(card => card != move.CardNumber), afterMove.Cards);
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesTryPlace()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        _ = TestValue.Require(game.ReadBoard(board.MatchId));
        _ = TestValue.Require(game.GetPrivateHand(board.MatchId, openingPlayer));

        Assert.Equal(MatchPlacementResult.StaleRevision, game.TryPlace(board.MatchId, openingPlayer, move));
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesPreservedBoardRevision()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation next = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchPrivateHand afterMove = TestValue.Require(game.GetPrivateHand(board.MatchId, openingPlayer));
        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(next.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(next.MatchId, afterMove.PlayerId));

        Assert.Equal(next.Revision, preservedBoard.Revision);
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesPreservedBoardCurrentTurnPlayerId()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation next = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchPrivateHand afterMove = TestValue.Require(game.GetPrivateHand(board.MatchId, openingPlayer));
        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(next.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(next.MatchId, afterMove.PlayerId));

        Assert.Equal(next.CurrentTurnPlayerId, preservedBoard.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesRoundNumber()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation next = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchPrivateHand afterMove = TestValue.Require(game.GetPrivateHand(board.MatchId, openingPlayer));
        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(next.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(next.MatchId, afterMove.PlayerId));

        Assert.Equal(next.RoundNumber, preservedBoard.RoundNumber);
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesPiles()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation next = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchPrivateHand afterMove = TestValue.Require(game.GetPrivateHand(board.MatchId, openingPlayer));
        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation preservedBoard = TestValue.Require(game.ReadBoard(next.MatchId));
        _ = TestValue.Require(
            game.GetPrivateHand(next.MatchId, afterMove.PlayerId));

        Assert.Equal(
            next.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)),
            preservedBoard.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)));
    }

    [Fact]
    public void TryPlace_ValidCard_MatchesPreservedHandCards()
    {
        var (game, board, hand, move, waitingPlayer) = FindPlayableMove();
        Guid openingPlayer = board.CurrentTurnPlayerId;

        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        MatchObservation next = TestValue.Require(game.ReadBoard(board.MatchId));
        MatchPrivateHand afterMove = TestValue.Require(game.GetPrivateHand(board.MatchId, openingPlayer));
        _ = game.TryPlace(board.MatchId, openingPlayer, move);
        _ = TestValue.Require(game.ReadBoard(next.MatchId));
        MatchPrivateHand preservedHand = TestValue.Require(
            game.GetPrivateHand(next.MatchId, afterMove.PlayerId));

        Assert.Equal(afterMove.Cards, preservedHand.Cards);
    }

    private static (InMemoryMatchSessionStarter Game, MatchObservation Board, MatchPrivateHand Hand,
        MatchPlacement Move, Guid WaitingPlayer) FindPlayableMove()
    {
        const int MaximumAttempts = 100;
        for (int attempt = 0; attempt < MaximumAttempts; attempt++)
        {
            var (game, matchId, _, _) = Create();
            MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
            MatchPrivateHand hand = TestValue.Require(game.GetPrivateHand(matchId, board.CurrentTurnPlayerId));
            MatchPlacement? move = (from card in hand.Cards
                                    from pile in board.Piles
                                    where MatchPlacementRules.IsValid(TestValue.Require(pile.TopCardNumber), card)
                                    select new MatchPlacement(card, pile.Position, board.Revision))
                .Select(placement => (MatchPlacement?)placement).FirstOrDefault();
            if (move is MatchPlacement available)
            {
                Guid waiting = board.Players.First(player => player.PlayerId != board.CurrentTurnPlayerId).PlayerId;
                return (game, board, hand, available, waiting);
            }
        }

        throw new InvalidOperationException("The fixture could not generate a playable board.");
    }

    [Fact]
    public void TryPlace_UnknownPile_MatchesTryPlace()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        Guid openingPlayer = TestValue.Require(board).CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, openingPlayer));

        Assert.Equal(MatchPlacementResult.InvalidPile,
            state.Game.TryPlace(state.MatchId, openingPlayer, new MatchPlacement(hand.Cards[0], 5,
                TestValue.Require(board).Revision)));
    }

    [Fact]
    public void TryPlace_UnknownPile_MatchesRevision()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        Guid openingPlayer = TestValue.Require(board).CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, openingPlayer));
        _ = state.Game.TryPlace(state.MatchId, openingPlayer, new MatchPlacement(hand.Cards[0], 5,
                TestValue.Require(board).Revision));
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(TestValue.Require(board).MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(TestValue.Require(board).MatchId, hand.PlayerId));

        Assert.Equal(TestValue.Require(board).Revision, preservedBoard.Revision);
    }

    [Fact]
    public void TryPlace_UnknownPile_MatchesCurrentTurnPlayerId()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        Guid openingPlayer = TestValue.Require(board).CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, openingPlayer));
        _ = state.Game.TryPlace(state.MatchId, openingPlayer, new MatchPlacement(hand.Cards[0], 5,
                TestValue.Require(board).Revision));
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(TestValue.Require(board).MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(TestValue.Require(board).MatchId, hand.PlayerId));

        Assert.Equal(TestValue.Require(board).CurrentTurnPlayerId, preservedBoard.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryPlace_UnknownPile_MatchesRoundNumber()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        Guid openingPlayer = TestValue.Require(board).CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, openingPlayer));
        _ = state.Game.TryPlace(state.MatchId, openingPlayer, new MatchPlacement(hand.Cards[0], 5,
                TestValue.Require(board).Revision));
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(TestValue.Require(board).MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(TestValue.Require(board).MatchId, hand.PlayerId));

        Assert.Equal(TestValue.Require(board).RoundNumber, preservedBoard.RoundNumber);
    }

    [Fact]
    public void TryPlace_UnknownPile_MatchesPiles()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        Guid openingPlayer = TestValue.Require(board).CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, openingPlayer));
        _ = state.Game.TryPlace(state.MatchId, openingPlayer, new MatchPlacement(hand.Cards[0], 5,
                TestValue.Require(board).Revision));
        MatchObservation preservedBoard = TestValue.Require(state.Game.ReadBoard(TestValue.Require(board).MatchId));
        _ = TestValue.Require(
            state.Game.GetPrivateHand(TestValue.Require(board).MatchId, hand.PlayerId));

        Assert.Equal(
            TestValue.Require(board).Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)),
            preservedBoard.Piles.Select(pile => (pile.Position, pile.TopCardNumber, pile.CardCount)));
    }

    [Fact]
    public void TryPlace_UnknownPile_MatchesCards()
    {
        var state = Create();
        var board = state.Game.ReadBoard(state.MatchId);
        Guid openingPlayer = TestValue.Require(board).CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(state.Game.GetPrivateHand(state.MatchId, openingPlayer));
        _ = state.Game.TryPlace(state.MatchId, openingPlayer, new MatchPlacement(hand.Cards[0], 5,
                TestValue.Require(board).Revision));
        _ = TestValue.Require(state.Game.ReadBoard(TestValue.Require(board).MatchId));
        MatchPrivateHand preservedHand = TestValue.Require(
            state.Game.GetPrivateHand(TestValue.Require(board).MatchId, hand.PlayerId));

        Assert.Equal(hand.Cards, preservedHand.Cards);
    }

}

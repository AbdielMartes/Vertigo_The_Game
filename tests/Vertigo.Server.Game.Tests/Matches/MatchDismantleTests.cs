using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchDismantleTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.UnixEpoch;

    [Fact]
    public void TryDismantle_PlacementOnAnotherTower_MatchesResult()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [80, 90, 1, 70]);
        Dismantle(match, 1);
        MatchObservation board = match.ToBoard();
        Guid active = board.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(active));

        MatchDismantleResult result = match.TryDismantle(active, new MatchDismantle(1, board.Revision), Now);

        Assert.Equal(MatchDismantleResult.PlacementAvailable, result);
    }

    [Fact]
    public void TryDismantle_PlacementOnAnotherTower_MatchesRevision()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [80, 90, 1, 70]);
        Dismantle(match, 1);
        MatchObservation board = match.ToBoard();
        Guid active = board.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(active));

        _ = match.TryDismantle(active, new MatchDismantle(1, board.Revision), Now);

        Assert.Equal(board.Revision, match.ToBoard().Revision);
    }

    [Fact]
    public void TryDismantle_PlacementOnAnotherTower_MatchesCurrentTurnPlayerId()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [80, 90, 1, 70]);
        Dismantle(match, 1);
        MatchObservation board = match.ToBoard();
        Guid active = board.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(active));

        _ = match.TryDismantle(active, new MatchDismantle(1, board.Revision), Now);

        Assert.Equal(active, match.ToBoard().CurrentTurnPlayerId);
    }

    [Fact]
    public void TryDismantle_PlacementOnAnotherTower_MatchesTopCardNumber()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [80, 90, 1, 70]);
        Dismantle(match, 1);
        MatchObservation board = match.ToBoard();
        Guid active = board.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(active));

        _ = match.TryDismantle(active, new MatchDismantle(1, board.Revision), Now);

        Assert.Equal(90, match.ToBoard().Piles[0].TopCardNumber);
    }

    [Fact]
    public void TryDismantle_PlacementOnAnotherTower_MatchesPlayers()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [80, 90, 1, 70]);
        Dismantle(match, 1);
        MatchObservation board = match.ToBoard();
        Guid active = board.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(active));

        _ = match.TryDismantle(active, new MatchDismantle(1, board.Revision), Now);

        Assert.Equal(board.Players.Select(player => player.FloorsBuilt),
            match.ToBoard().Players.Select(player => player.FloorsBuilt));
    }

    [Fact]
    public void TryDismantle_PlacementOnAnotherTower_MatchesCards()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [80, 90, 1, 70]);
        Dismantle(match, 1);
        MatchObservation board = match.ToBoard();
        Guid active = board.CurrentTurnPlayerId;
        MatchPrivateHand hand = TestValue.Require(match.ToPrivateHand(active));

        _ = match.TryDismantle(active, new MatchDismantle(1, board.Revision), Now);

        Assert.Equal(hand.Cards, TestValue.Require(match.ToPrivateHand(active)).Cards);
    }

    [Fact]
    public void TryDismantle_PlacementOnAnotherTower_MatchesMasterPlans()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [80, 90, 1, 70]);
        Dismantle(match, 1);
        MatchObservation board = match.ToBoard();
        Guid active = board.CurrentTurnPlayerId;
        _ = TestValue.Require(match.ToPrivateHand(active));

        _ = match.TryDismantle(active, new MatchDismantle(1, board.Revision), Now);
        _ = TestValue.Require(match.ToPrivateHand(active)).Cards;

        Assert.Equal(0, TestValue.Require(match.ToPrivateHand(active)).MasterPlans);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesCurrentTurnPlayerId()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));

        Assert.Equal(opener, before.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesCardCount()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));

        Assert.Equal(13, before.Piles[0].CardCount);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesFloorsBuilt()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));

        Assert.Equal(0, before.Players.Single(player => player.PlayerId == opener).FloorsBuilt);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesResult()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        MatchDismantleResult result = match.TryDismantle(opener, move, Now);
        _ = match.TryDismantle(opener, move, Now);

        Assert.Equal(MatchDismantleResult.Applied, result);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesRepeated()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        _ = match.TryDismantle(opener, move, Now);
        MatchDismantleResult repeated = match.TryDismantle(opener, move, Now);

        Assert.Equal(MatchDismantleResult.StaleRevision, repeated);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesRevision()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        _ = match.TryDismantle(opener, move, Now);
        _ = match.TryDismantle(opener, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Revision + 1, after.Revision);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesRoundNumber()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        _ = match.TryDismantle(opener, move, Now);
        _ = match.TryDismantle(opener, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(1, after.RoundNumber);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesAfterCurrentTurnPlayerId()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        _ = match.TryDismantle(opener, move, Now);
        _ = match.TryDismantle(opener, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Players.Single(player => player.PlayerId != opener).PlayerId, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesTopCardNumber()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        _ = match.TryDismantle(opener, move, Now);
        _ = match.TryDismantle(opener, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(70, after.Piles[0].TopCardNumber);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesPilesCardCount()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        _ = match.TryDismantle(opener, move, Now);
        _ = match.TryDismantle(opener, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(1, after.Piles[0].CardCount);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesSingleFloorsBuilt()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        _ = match.TryDismantle(opener, move, Now);
        _ = match.TryDismantle(opener, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(10, after.Players.Single(player => player.PlayerId == opener).FloorsBuilt);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesGlobalFloors()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        _ = match.TryDismantle(opener, move, Now);
        _ = match.TryDismantle(opener, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(0, after.Players.Single(player => player.PlayerId == opener).GlobalFloors);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesMasterPlans()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        _ = match.TryDismantle(opener, move, Now);
        _ = match.TryDismantle(opener, move, Now);
        _ = match.ToBoard();

        Assert.Equal(1, TestValue.Require(match.ToPrivateHand(opener)).MasterPlans);
    }

    [Fact]
    public void TryDismantle_ThirteenBlocks_MatchesCards()
    {
        MatchRecord match = Create(
            new[] { 3, 5, 7, 9, 11, 13, 41, 43, 45, 47 },
            new[] { 2, 4, 6, 8, 10, 12, 14, 40, 42, 81 },
            [1, 70, 71]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        for (int module = 3; module <= 14; module++)
        {
            Place(match, module);
        }

        MatchObservation before = match.ToBoard();
        MatchPrivateHand hand = TestValue.Require(match.ToPrivateHand(opener));
        MatchDismantle move = new(1, before.Revision);

        _ = match.TryDismantle(opener, move, Now);
        _ = match.TryDismantle(opener, move, Now);
        _ = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(opener)).MasterPlans;

        Assert.Equal(hand.Cards, TestValue.Require(match.ToPrivateHand(opener)).Cards);
    }

    [Fact]
    public void TryDismantle_EmptyDeckAndAnotherPlayerCanPlace_MatchesResult()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        MatchObservation before = match.ToBoard();
        Guid blocked = before.CurrentTurnPlayerId;
        MatchDismantleResult result = match.TryDismantle(blocked, new MatchDismantle(2, before.Revision), Now);

        Assert.Equal(MatchDismantleResult.Applied, result);
    }

    [Fact]
    public void TryDismantle_EmptyDeckAndAnotherPlayerCanPlace_MatchesRoundNumber()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        MatchObservation before = match.ToBoard();
        Guid blocked = before.CurrentTurnPlayerId;
        _ = match.TryDismantle(blocked, new MatchDismantle(2, before.Revision), Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(1, after.RoundNumber);
    }

    [Fact]
    public void TryDismantle_EmptyDeckAndAnotherPlayerCanPlace_MatchesCurrentTurnPlayerId()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        MatchObservation before = match.ToBoard();
        Guid blocked = before.CurrentTurnPlayerId;
        _ = match.TryDismantle(blocked, new MatchDismantle(2, before.Revision), Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(match.Creation.PlayerIds[0], after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryDismantle_EmptyDeckAndAnotherPlayerCanPlace_LeavesUnsetTopCardNumber()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        MatchObservation before = match.ToBoard();
        Guid blocked = before.CurrentTurnPlayerId;
        _ = match.TryDismantle(blocked, new MatchDismantle(2, before.Revision), Now);
        MatchObservation after = match.ToBoard();

        Assert.Null(after.Piles[1].TopCardNumber);
    }

    [Fact]
    public void TryDismantle_EmptyDeckAndAnotherPlayerCanPlace_MatchesCardCount()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        MatchObservation before = match.ToBoard();
        Guid blocked = before.CurrentTurnPlayerId;
        _ = match.TryDismantle(blocked, new MatchDismantle(2, before.Revision), Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(0, after.Piles[1].CardCount);
    }

    [Fact]
    public void TryDismantle_EmptyDeckAndAnotherPlayerCanPlace_MatchesFloorsBuilt()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        MatchObservation before = match.ToBoard();
        Guid blocked = before.CurrentTurnPlayerId;
        _ = match.TryDismantle(blocked, new MatchDismantle(2, before.Revision), Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(1, after.Players.Single(player => player.PlayerId == blocked).FloorsBuilt);
    }

    [Fact]
    public void TryDismantle_EmptyDeckAndAnotherPlayerCanPlace_MatchesMasterPlans()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        MatchObservation before = match.ToBoard();
        Guid blocked = before.CurrentTurnPlayerId;
        _ = match.TryDismantle(blocked, new MatchDismantle(2, before.Revision), Now);
        _ = match.ToBoard();

        Assert.Equal(0, TestValue.Require(match.ToPrivateHand(blocked)).MasterPlans);
    }

    [Theory]
    [InlineData(-1L, MatchDismantleResult.StaleRevision)]
    [InlineData(0L, MatchDismantleResult.NotYourTurn)]
    public void TryDismantle_WaitingPlayerRequest_MatchesResult(
        long revisionOffset,
        MatchDismantleResult expected)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = waiting;
        MatchDismantle move = new(1, before.Revision + revisionOffset);

        MatchDismantleResult result = match.TryDismantle(playerId, move, Now);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(0L)]
    public void TryDismantle_WaitingPlayerRequest_MatchesRevision(
        long revisionOffset)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = waiting;
        MatchDismantle move = new(1, before.Revision + revisionOffset);

        _ = match.TryDismantle(playerId, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Revision, after.Revision);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(0L)]
    public void TryDismantle_WaitingPlayerRequest_MatchesCurrentTurnPlayerId(
        long revisionOffset)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = waiting;
        MatchDismantle move = new(1, before.Revision + revisionOffset);

        _ = match.TryDismantle(playerId, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(0L)]
    public void TryDismantle_WaitingPlayerRequest_MatchesPiles(
        long revisionOffset)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = waiting;
        MatchDismantle move = new(1, before.Revision + revisionOffset);

        _ = match.TryDismantle(playerId, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)),
            after.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)));
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(0L)]
    public void TryDismantle_WaitingPlayerRequest_MatchesPlayers(
        long revisionOffset)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = waiting;
        MatchDismantle move = new(1, before.Revision + revisionOffset);

        _ = match.TryDismantle(playerId, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Players.Select(player => (player.FloorsBuilt, player.GlobalFloors)),
            after.Players.Select(player => (player.FloorsBuilt, player.GlobalFloors)));
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(0L)]
    public void TryDismantle_WaitingPlayerRequest_MatchesCards(
        long revisionOffset)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        MatchPrivateHand activeHand = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = waiting;
        MatchDismantle move = new(1, before.Revision + revisionOffset);

        _ = match.TryDismantle(playerId, move, Now);
        _ = match.ToBoard();

        Assert.Equal(activeHand.Cards, TestValue.Require(match.ToPrivateHand(active)).Cards);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(0L)]
    public void TryDismantle_WaitingPlayerRequest_MatchesRequireCards(
        long revisionOffset)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        MatchPrivateHand waitingHand = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = waiting;
        MatchDismantle move = new(1, before.Revision + revisionOffset);

        _ = match.TryDismantle(playerId, move, Now);
        _ = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active)).Cards;

        Assert.Equal(waitingHand.Cards, TestValue.Require(match.ToPrivateHand(waiting)).Cards);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(0L)]
    public void TryDismantle_WaitingPlayerRequest_MatchesMasterPlans(
        long revisionOffset)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        MatchPrivateHand activeHand = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = waiting;
        MatchDismantle move = new(1, before.Revision + revisionOffset);

        _ = match.TryDismantle(playerId, move, Now);
        _ = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active)).Cards;
        _ = TestValue.Require(match.ToPrivateHand(waiting)).Cards;

        Assert.Equal(activeHand.MasterPlans, TestValue.Require(match.ToPrivateHand(active)).MasterPlans);
    }

    [Theory]
    [InlineData(-1L)]
    [InlineData(0L)]
    public void TryDismantle_WaitingPlayerRequest_MatchesRequireMasterPlans(
        long revisionOffset)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        MatchPrivateHand waitingHand = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = waiting;
        MatchDismantle move = new(1, before.Revision + revisionOffset);

        _ = match.TryDismantle(playerId, move, Now);
        _ = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active)).Cards;
        _ = TestValue.Require(match.ToPrivateHand(waiting)).Cards;
        _ = TestValue.Require(match.ToPrivateHand(active)).MasterPlans;

        Assert.Equal(waitingHand.MasterPlans, TestValue.Require(match.ToPrivateHand(waiting)).MasterPlans);
    }

    [Theory]
    [InlineData(2, MatchDismantleResult.EmptyPile)]
    [InlineData(5, MatchDismantleResult.InvalidPile)]
    public void TryDismantle_InvalidActivePlayerPile_MatchesResult(
        int pilePosition,
        MatchDismantleResult expected)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = active;
        MatchDismantle move = new(pilePosition, before.Revision);

        MatchDismantleResult result = match.TryDismantle(playerId, move, Now);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TryDismantle_InvalidActivePlayerPile_MatchesRevision(
        int pilePosition)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = active;
        MatchDismantle move = new(pilePosition, before.Revision);

        _ = match.TryDismantle(playerId, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Revision, after.Revision);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TryDismantle_InvalidActivePlayerPile_MatchesCurrentTurnPlayerId(
        int pilePosition)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = active;
        MatchDismantle move = new(pilePosition, before.Revision);

        _ = match.TryDismantle(playerId, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.CurrentTurnPlayerId, after.CurrentTurnPlayerId);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TryDismantle_InvalidActivePlayerPile_MatchesPiles(
        int pilePosition)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = active;
        MatchDismantle move = new(pilePosition, before.Revision);

        _ = match.TryDismantle(playerId, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)),
            after.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TryDismantle_InvalidActivePlayerPile_MatchesPlayers(
        int pilePosition)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = active;
        MatchDismantle move = new(pilePosition, before.Revision);

        _ = match.TryDismantle(playerId, move, Now);
        MatchObservation after = match.ToBoard();

        Assert.Equal(before.Players.Select(player => (player.FloorsBuilt, player.GlobalFloors)),
            after.Players.Select(player => (player.FloorsBuilt, player.GlobalFloors)));
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TryDismantle_InvalidActivePlayerPile_MatchesCards(
        int pilePosition)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        MatchPrivateHand activeHand = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = active;
        MatchDismantle move = new(pilePosition, before.Revision);

        _ = match.TryDismantle(playerId, move, Now);
        _ = match.ToBoard();

        Assert.Equal(activeHand.Cards, TestValue.Require(match.ToPrivateHand(active)).Cards);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TryDismantle_InvalidActivePlayerPile_MatchesRequireCards(
        int pilePosition)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        MatchPrivateHand waitingHand = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = active;
        MatchDismantle move = new(pilePosition, before.Revision);

        _ = match.TryDismantle(playerId, move, Now);
        _ = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active)).Cards;

        Assert.Equal(waitingHand.Cards, TestValue.Require(match.ToPrivateHand(waiting)).Cards);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TryDismantle_InvalidActivePlayerPile_MatchesMasterPlans(
        int pilePosition)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        MatchPrivateHand activeHand = TestValue.Require(match.ToPrivateHand(active));
        _ = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = active;
        MatchDismantle move = new(pilePosition, before.Revision);

        _ = match.TryDismantle(playerId, move, Now);
        _ = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active)).Cards;
        _ = TestValue.Require(match.ToPrivateHand(waiting)).Cards;

        Assert.Equal(activeHand.MasterPlans, TestValue.Require(match.ToPrivateHand(active)).MasterPlans);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TryDismantle_InvalidActivePlayerPile_MatchesRequireMasterPlans(
        int pilePosition)
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();
        Guid active = match.Creation.PlayerIds[0];
        Guid waiting = match.Creation.PlayerIds[1];
        Dismantle(match, 2);
        MatchObservation before = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active));
        MatchPrivateHand waitingHand = TestValue.Require(match.ToPrivateHand(waiting));

        Guid playerId = active;
        MatchDismantle move = new(pilePosition, before.Revision);

        _ = match.TryDismantle(playerId, move, Now);
        _ = match.ToBoard();
        _ = TestValue.Require(match.ToPrivateHand(active)).Cards;
        _ = TestValue.Require(match.ToPrivateHand(waiting)).Cards;
        _ = TestValue.Require(match.ToPrivateHand(active)).MasterPlans;

        Assert.Equal(waitingHand.MasterPlans, TestValue.Require(match.ToPrivateHand(waiting)).MasterPlans);
    }

    [Fact]
    public void TryDismantle_ThreeBlocksAndExhaustedDeck_MatchesPlansBeforeClosure()
    {
        MatchRecord match = Create(
            new[] { 31, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
            new[] { 32, 81, 10, 11, 12, 13, 14, 15, 16, 17 },
            [30, 80]);
        Guid scorer = match.Creation.PlayerIds[0];
        Place(match, 31);
        Place(match, 32);
        MatchObservation before = match.ToBoard();

        _ = match.TryDismantle(scorer, new MatchDismantle(1, before.Revision), Now);
        bool continuedFirstRound = match.ToBoard().RoundNumber == 1;
        int? plansBeforeClosure = null;
        if (continuedFirstRound)
        {
            plansBeforeClosure = TestValue.Require(match.ToPrivateHand(scorer)).MasterPlans;
            Place(match, 81);
        }

        Assert.Equal(continuedFirstRound ? 1 : (int?)null, plansBeforeClosure);
    }

    [Fact]
    public void TryDismantle_ThreeBlocksAndExhaustedDeck_MatchesResult()
    {
        MatchRecord match = Create(
            new[] { 31, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
            new[] { 32, 81, 10, 11, 12, 13, 14, 15, 16, 17 },
            [30, 80]);
        Guid scorer = match.Creation.PlayerIds[0];
        Place(match, 31);
        Place(match, 32);
        MatchObservation before = match.ToBoard();

        MatchDismantleResult result = match.TryDismantle(scorer, new MatchDismantle(1, before.Revision), Now);
        bool continuedFirstRound = match.ToBoard().RoundNumber == 1;
        int? plansBeforeClosure = null;
        if (continuedFirstRound)
        {
            plansBeforeClosure = TestValue.Require(match.ToPrivateHand(scorer)).MasterPlans;
            Place(match, 81);
        }

        Assert.Equal(MatchDismantleResult.Applied, result);
    }

    [Fact]
    public void TryDismantle_ThreeBlocksAndExhaustedDeck_MatchesRoundNumber()
    {
        MatchRecord match = Create(
            new[] { 31, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
            new[] { 32, 81, 10, 11, 12, 13, 14, 15, 16, 17 },
            [30, 80]);
        Guid scorer = match.Creation.PlayerIds[0];
        Place(match, 31);
        Place(match, 32);
        MatchObservation before = match.ToBoard();

        _ = match.TryDismantle(scorer, new MatchDismantle(1, before.Revision), Now);
        bool continuedFirstRound = match.ToBoard().RoundNumber == 1;
        int? plansBeforeClosure = null;
        if (continuedFirstRound)
        {
            plansBeforeClosure = TestValue.Require(match.ToPrivateHand(scorer)).MasterPlans;
            Place(match, 81);
        }
        MatchObservation after = match.ToBoard();

        Assert.Equal(2, after.RoundNumber);
    }

    [Fact]
    public void TryDismantle_ThreeBlocksAndExhaustedDeck_MatchesCurrentTurnPlayerId()
    {
        MatchRecord match = Create(
            new[] { 31, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
            new[] { 32, 81, 10, 11, 12, 13, 14, 15, 16, 17 },
            [30, 80]);
        Guid scorer = match.Creation.PlayerIds[0];
        Guid other = match.Creation.PlayerIds[1];
        Place(match, 31);
        Place(match, 32);
        MatchObservation before = match.ToBoard();

        _ = match.TryDismantle(scorer, new MatchDismantle(1, before.Revision), Now);
        bool continuedFirstRound = match.ToBoard().RoundNumber == 1;
        int? plansBeforeClosure = null;
        if (continuedFirstRound)
        {
            plansBeforeClosure = TestValue.Require(match.ToPrivateHand(scorer)).MasterPlans;
            Place(match, 81);
        }
        MatchObservation after = match.ToBoard();

        Assert.Equal(other, after.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryDismantle_ThreeBlocksAndExhaustedDeck_MatchesGlobalFloors()
    {
        MatchRecord match = Create(
            new[] { 31, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
            new[] { 32, 81, 10, 11, 12, 13, 14, 15, 16, 17 },
            [30, 80]);
        Guid scorer = match.Creation.PlayerIds[0];
        Place(match, 31);
        Place(match, 32);
        MatchObservation before = match.ToBoard();

        _ = match.TryDismantle(scorer, new MatchDismantle(1, before.Revision), Now);
        bool continuedFirstRound = match.ToBoard().RoundNumber == 1;
        int? plansBeforeClosure = null;
        if (continuedFirstRound)
        {
            plansBeforeClosure = TestValue.Require(match.ToPrivateHand(scorer)).MasterPlans;
            Place(match, 81);
        }
        MatchObservation after = match.ToBoard();

        Assert.Equal(3, after.Players.Single(player => player.PlayerId == scorer).GlobalFloors);
    }

    [Fact]
    public void TryDismantle_ThreeBlocksAndExhaustedDeck_ExcludesPlayers()
    {
        MatchRecord match = Create(
            new[] { 31, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
            new[] { 32, 81, 10, 11, 12, 13, 14, 15, 16, 17 },
            [30, 80]);
        Guid scorer = match.Creation.PlayerIds[0];
        Place(match, 31);
        Place(match, 32);
        MatchObservation before = match.ToBoard();

        _ = match.TryDismantle(scorer, new MatchDismantle(1, before.Revision), Now);
        bool continuedFirstRound = match.ToBoard().RoundNumber == 1;
        int? plansBeforeClosure = null;
        if (continuedFirstRound)
        {
            plansBeforeClosure = TestValue.Require(match.ToPrivateHand(scorer)).MasterPlans;
            Place(match, 81);
        }
        MatchObservation after = match.ToBoard();

        Assert.DoesNotContain(after.Players, player => player.FloorsBuilt != 0);
    }

    [Fact]
    public void TryDismantle_ThreeBlocksAndExhaustedDeck_ExcludesHands()
    {
        MatchRecord match = Create(
            new[] { 31, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
            new[] { 32, 81, 10, 11, 12, 13, 14, 15, 16, 17 },
            [30, 80]);
        Guid scorer = match.Creation.PlayerIds[0];
        Place(match, 31);
        Place(match, 32);
        MatchObservation before = match.ToBoard();

        _ = match.TryDismantle(scorer, new MatchDismantle(1, before.Revision), Now);
        bool continuedFirstRound = match.ToBoard().RoundNumber == 1;
        int? plansBeforeClosure = null;
        if (continuedFirstRound)
        {
            plansBeforeClosure = TestValue.Require(match.ToPrivateHand(scorer)).MasterPlans;
            Place(match, 81);
        }
        _ = match.ToBoard();
        MatchPrivateHand[] hands = match.Creation.PlayerIds
            .Select(player => TestValue.Require(match.ToPrivateHand(player))).ToArray();

        Assert.DoesNotContain(hands, hand => hand.MasterPlans != 0);
    }

    [Fact]
    public void TryDismantle_ThreeBlocksAndExhaustedDeck_ExcludesHandsHands()
    {
        MatchRecord match = Create(
            new[] { 31, 1, 2, 3, 4, 5, 6, 7, 8, 9 },
            new[] { 32, 81, 10, 11, 12, 13, 14, 15, 16, 17 },
            [30, 80]);
        Guid scorer = match.Creation.PlayerIds[0];
        Place(match, 31);
        Place(match, 32);
        MatchObservation before = match.ToBoard();

        _ = match.TryDismantle(scorer, new MatchDismantle(1, before.Revision), Now);
        bool continuedFirstRound = match.ToBoard().RoundNumber == 1;
        int? plansBeforeClosure = null;
        if (continuedFirstRound)
        {
            plansBeforeClosure = TestValue.Require(match.ToPrivateHand(scorer)).MasterPlans;
            Place(match, 81);
        }
        _ = match.ToBoard();
        MatchPrivateHand[] hands = match.Creation.PlayerIds
            .Select(player => TestValue.Require(match.ToPrivateHand(player))).ToArray();

        Assert.DoesNotContain(hands, hand => hand.Cards.Count != 10);
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_AdvancesRoundNumbers()
    {
        var (_, before, _, _) = ExhaustThreeRounds();

        Assert.Equal(new int?[] { 1, 2, 3 }, before.Select(board => board.RoundNumber));
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_AlternatesRoundOpeners()
    {
        var (match, before, _, _) = ExhaustThreeRounds();
        IReadOnlyList<Guid> players = match.Creation.PlayerIds;

        Assert.Equal(new[] { players[0], players[1], players[0] }, before.Select(board => board.CurrentTurnPlayerId));
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_AcceptsEveryOpener()
    {
        var (_, _, _, outcomes) = ExhaustThreeRounds();

        Assert.Equal(Enumerable.Repeat(MatchDismantleResult.Applied, 3), outcomes);
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_RevisesOncePerRound()
    {
        var (_, before, after, _) = ExhaustThreeRounds();

        Assert.Equal(Enumerable.Repeat(1L, 3), after.Zip(before, (next, prior) => next.Revision - prior.Revision));
    }

    [Fact]
    public void TryDismantle_ExhaustionBeforeLastRound_ResetsBuiltFloors()
    {
        var (_, _, after, _) = ExhaustThreeRounds();

        Assert.DoesNotContain(after.Take(2).SelectMany(board => board.Players), player => player.FloorsBuilt != 0);
    }

    [Fact]
    public void TryDismantle_ExhaustionBeforeLastRound_RestartsWithOneTower()
    {
        var (_, _, after, _) = ExhaustThreeRounds();

        Assert.Equal(new[] { 1, 1 }, after.Take(2).Select(board => board.Piles.Count));
    }

    [Fact]
    public void TryDismantle_ExhaustionBeforeLastRound_RestartsWithOneFoundation()
    {
        var (_, _, after, _) = ExhaustThreeRounds();

        Assert.Equal(new[] { 1, 1 }, after.Take(2).Select(board => board.Piles[0].CardCount));
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_MatchesLifecycleStatus()
    {
        var (match, before, after, _) = ExhaustThreeRounds();
        Guid initialOpener = before[0].CurrentTurnPlayerId;
        _ = match.Creation.PlayerIds.Single(playerId => playerId != initialOpener);

        Assert.Equal(MatchLifecycleStatus.Finished, match.LifecycleStatus);
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_MatchesCurrentTurnPlayerId()
    {
        var (match, before, after, _) = ExhaustThreeRounds();
        MatchObservation final = after[^1];
        Guid initialOpener = before[0].CurrentTurnPlayerId;
        _ = match.Creation.PlayerIds.Single(playerId => playerId != initialOpener);

        Assert.Equal(Guid.Empty, final.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_MatchesSingle()
    {
        var (match, before, after, _) = ExhaustThreeRounds();
        MatchObservation final = after[^1];
        Guid initialOpener = before[0].CurrentTurnPlayerId;
        _ = match.Creation.PlayerIds.Single(playerId => playerId != initialOpener);

        Assert.Equal(initialOpener, final.WinnerIds.First());
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_HasOneWinnerIds()
    {
        var (match, before, after, _) = ExhaustThreeRounds();
        MatchObservation final = after[^1];
        Guid initialOpener = before[0].CurrentTurnPlayerId;
        _ = match.Creation.PlayerIds.Single(playerId => playerId != initialOpener);

        Assert.Single(final.WinnerIds);
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_MatchesGlobalFloors()
    {
        var (match, before, after, _) = ExhaustThreeRounds();
        MatchObservation final = after[^1];
        Guid initialOpener = before[0].CurrentTurnPlayerId;
        _ = match.Creation.PlayerIds.Single(playerId => playerId != initialOpener);

        Assert.Equal(2, final.Players.Single(player => player.PlayerId == initialOpener).GlobalFloors);
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_MatchesSingleGlobalFloors()
    {
        var (match, before, after, _) = ExhaustThreeRounds();
        MatchObservation final = after[^1];
        Guid initialOpener = before[0].CurrentTurnPlayerId;
        Guid other = match.Creation.PlayerIds.Single(playerId => playerId != initialOpener);

        Assert.Equal(1, final.Players.Single(player => player.PlayerId == other).GlobalFloors);
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_MatchesFinalPosition()
    {
        var (match, before, after, _) = ExhaustThreeRounds();
        MatchObservation final = after[^1];
        Guid initialOpener = before[0].CurrentTurnPlayerId;
        _ = match.Creation.PlayerIds.Single(playerId => playerId != initialOpener);

        Assert.Equal(1, final.Players.Single(player => player.PlayerId == initialOpener).FinalPosition);
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_MatchesSingleFinalPosition()
    {
        var (match, before, after, _) = ExhaustThreeRounds();
        MatchObservation final = after[^1];
        Guid initialOpener = before[0].CurrentTurnPlayerId;
        Guid other = match.Creation.PlayerIds.Single(playerId => playerId != initialOpener);

        Assert.Equal(2, final.Players.Single(player => player.PlayerId == other).FinalPosition);
    }

    [Fact]
    public void TryDismantle_ExhaustionAcrossThreeRounds_MatchesTryDismantle()
    {
        var (match, before, after, _) = ExhaustThreeRounds();
        MatchObservation final = after[^1];
        Guid initialOpener = before[0].CurrentTurnPlayerId;
        _ = match.Creation.PlayerIds.Single(playerId => playerId != initialOpener);

        Assert.Equal(MatchDismantleResult.MatchUnavailable,
            match.TryDismantle(initialOpener, new MatchDismantle(1, final.Revision), Now));
    }

    private static (MatchRecord Match, MatchObservation[] Before, MatchObservation[] After,
        MatchDismantleResult[] Outcomes) ExhaustThreeRounds()
    {
        MatchRecord match = Create(Enumerable.Range(1, 10), Enumerable.Range(11, 10), [90]);
        Guid initialOpener = match.ToBoard().CurrentTurnPlayerId;
        Guid other = match.Creation.PlayerIds.Single(player => player != initialOpener);
        MatchObservation[] before = new MatchObservation[3];
        MatchObservation[] after = new MatchObservation[3];
        MatchDismantleResult[] outcomes = new MatchDismantleResult[3];
        for (int index = 0; index < before.Length; index++)
        {
            MatchObservation board = match.ToBoard();
            before[index] = board;
            Guid opener = index == 1 ? other : initialOpener;
            outcomes[index] = match.TryDismantle(opener, new MatchDismantle(1, board.Revision), Now);
            after[index] = match.ToBoard();
        }

        return (match, before, after, outcomes);
    }

    [Fact]
    public void TryPlace_EmptyHand_MatchesRoundNumber()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [1, 90, 95, 100, 70]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        int firstModule = TestValue.Require(match.ToPrivateHand(opener)).Cards.Min();
        for (int module = firstModule; module < firstModule + 19; module++)
        {
            Place(match, module);
        }

        MatchObservation next = match.ToBoard();

        Assert.Equal(2, next.RoundNumber);
    }

    [Fact]
    public void TryPlace_EmptyHand_MatchesRevision()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [1, 90, 95, 100, 70]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        int firstModule = TestValue.Require(match.ToPrivateHand(opener)).Cards.Min();
        for (int module = firstModule; module < firstModule + 19; module++)
        {
            Place(match, module);
        }

        MatchObservation next = match.ToBoard();

        Assert.Equal(20, next.Revision);
    }

    [Fact]
    public void TryPlace_EmptyHand_MatchesCurrentTurnPlayerId()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [1, 90, 95, 100, 70]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        int firstModule = TestValue.Require(match.ToPrivateHand(opener)).Cards.Min();
        for (int module = firstModule; module < firstModule + 19; module++)
        {
            Place(match, module);
        }

        MatchObservation next = match.ToBoard();

        Assert.Equal(match.Creation.PlayerIds.Single(playerId => playerId != opener), next.CurrentTurnPlayerId);
    }

    [Fact]
    public void TryPlace_RepeatedClosingPlacement_DoesNotAwardBonusTwice()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [1, 90, 95, 100, 70]);
        Guid closer = match.ToBoard().CurrentTurnPlayerId;
        int firstModule = TestValue.Require(match.ToPrivateHand(closer)).Cards.Min();
        int lastModule = firstModule + 18;
        for (int module = firstModule; module < lastModule; module++)
        {
            Place(match, module);
        }
        MatchPlacement finalPlacement = new(lastModule, 1, match.BoardRevision);
        match.TryPlace(closer, finalPlacement, Now);

        match.TryPlace(closer, finalPlacement, Now);
        int score = match.ToBoard().Players.Single(player => player.PlayerId == closer).GlobalFloors;

        Assert.Equal(10, score);
    }

    [Fact]
    public void TryPlace_EmptyHand_AddsTenToClosersGlobalScore()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [1, 90, 95, 100, 70]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        int firstModule = TestValue.Require(match.ToPrivateHand(opener)).Cards.Min();
        for (int module = firstModule; module < firstModule + 19; module++)
        {
            Place(match, module);
        }

        MatchObservation next = match.ToBoard();

        Assert.Equal(10, next.Players.Single(player => player.PlayerId == opener).GlobalFloors);
    }

    [Fact]
    public void TryPlace_EmptyHand_HasOneRoundSummaries()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [1, 90, 95, 100, 70]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        int firstModule = TestValue.Require(match.ToPrivateHand(opener)).Cards.Min();
        for (int module = firstModule; module < firstModule + 19; module++)
        {
            Place(match, module);
        }

        MatchObservation next = match.ToBoard();
        MatchRoundSummary closure = Assert.Single(next.RoundSummaries);
    }

    [Fact]
    public void TryPlace_EmptyHand_MatchesClosureRoundNumber()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [1, 90, 95, 100, 70]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        int firstModule = TestValue.Require(match.ToPrivateHand(opener)).Cards.Min();
        for (int module = firstModule; module < firstModule + 19; module++)
        {
            Place(match, module);
        }

        MatchObservation next = match.ToBoard();
        MatchRoundSummary closure = next.RoundSummaries.First();

        Assert.Equal(1, closure.RoundNumber);
    }

    [Fact]
    public void TryPlace_EmptyHand_MatchesClosedByPlayerId()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [1, 90, 95, 100, 70]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        int firstModule = TestValue.Require(match.ToPrivateHand(opener)).Cards.Min();
        for (int module = firstModule; module < firstModule + 19; module++)
        {
            Place(match, module);
        }

        MatchObservation next = match.ToBoard();
        MatchRoundSummary closure = next.RoundSummaries.First();

        Assert.Equal(opener, closure.ClosedByPlayerId);
    }

    [Fact]
    public void TryPlace_EmptyHand_GrantsNoBonusToOtherPlayer()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [1, 90, 95, 100, 70]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        int firstModule = TestValue.Require(match.ToPrivateHand(opener)).Cards.Min();
        for (int module = firstModule; module < firstModule + 19; module++)
        {
            Place(match, module);
        }

        MatchObservation next = match.ToBoard();
        MatchRoundSummary closure = next.RoundSummaries.First();

        Assert.Equal(0, closure.Players.Single(player => player.PlayerId != opener).BonusFloors);
    }

    [Fact]
    public void TryPlace_EmptyHand_ExcludesPlayerIds()
    {
        MatchRecord match = Create(
            Enumerable.Range(1, 10).Select(module => module * 2),
            Enumerable.Range(1, 10).Select(module => module * 2 + 1),
            [1, 90, 95, 100, 70]);
        Guid opener = match.ToBoard().CurrentTurnPlayerId;
        int firstModule = TestValue.Require(match.ToPrivateHand(opener)).Cards.Min();
        for (int module = firstModule; module < firstModule + 19; module++)
        {
            Place(match, module);
        }

        MatchObservation next = match.ToBoard();
        _ = next.RoundSummaries.First();

        Assert.DoesNotContain(match.Creation.PlayerIds,
            playerId => TestValue.Require(match.ToPrivateHand(playerId)).Cards.Count != 10);
    }

    [Fact]
    public void TryDismantle_LastDeckCard_HasOnePiles()
    {
        MatchRecord match = Create(Enumerable.Range(1, 10), Enumerable.Range(81, 10), [70, 80]);
        _ = match.ToBoard();

        Dismantle(match, 1);

        MatchObservation after = match.ToBoard();
        MatchBoardPile tower = Assert.Single(after.Piles);
    }

    [Fact]
    public void TryDismantle_LastDeckCard_MatchesPosition()
    {
        MatchRecord match = Create(Enumerable.Range(1, 10), Enumerable.Range(81, 10), [70, 80]);
        _ = match.ToBoard();

        Dismantle(match, 1);

        MatchObservation after = match.ToBoard();
        MatchBoardPile tower = after.Piles.First();

        Assert.Equal(1, tower.Position);
    }

    [Fact]
    public void TryDismantle_LastDeckCard_MatchesTopCardNumber()
    {
        MatchRecord match = Create(Enumerable.Range(1, 10), Enumerable.Range(81, 10), [70, 80]);
        _ = match.ToBoard();

        Dismantle(match, 1);

        MatchObservation after = match.ToBoard();
        MatchBoardPile tower = after.Piles.First();

        Assert.Equal(80, tower.TopCardNumber);
    }

    [Fact]
    public void TryDismantle_LastDeckCard_MatchesCardCount()
    {
        MatchRecord match = Create(Enumerable.Range(1, 10), Enumerable.Range(81, 10), [70, 80]);
        _ = match.ToBoard();

        Dismantle(match, 1);

        MatchObservation after = match.ToBoard();
        MatchBoardPile tower = after.Piles.First();

        Assert.Equal(1, tower.CardCount);
    }

    [Fact]
    public void TryDismantle_LastDeckCard_MatchesRoundNumber()
    {
        MatchRecord match = Create(Enumerable.Range(1, 10), Enumerable.Range(81, 10), [70, 80]);
        _ = match.ToBoard();

        Dismantle(match, 1);

        MatchObservation after = match.ToBoard();
        _ = after.Piles.First();

        Assert.Equal(1, after.RoundNumber);
    }

    [Fact]
    public void TryDismantle_LastDeckCard_MatchesRevision()
    {
        MatchRecord match = Create(Enumerable.Range(1, 10), Enumerable.Range(81, 10), [70, 80]);
        MatchObservation before = match.ToBoard();

        Dismantle(match, 1);

        MatchObservation after = match.ToBoard();
        _ = after.Piles.First();

        Assert.Equal(before.Revision + 1, after.Revision);
    }

    [Fact]
    public void TryDismantle_NextRound_MatchesPiles()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        Assert.Equal(2, match.ToBoard().Piles.Count);
    }

    [Fact]
    public void TryDismantle_NextRound_MatchesRoundNumber()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        Dismantle(match, 2);
        Place(match, 2);
        Dismantle(match, 1);

        MatchObservation next = match.ToBoard();

        Assert.Equal(2, next.RoundNumber);
    }

    [Fact]
    public void TryDismantle_NextRound_HasOnePiles()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        Dismantle(match, 2);
        Place(match, 2);
        Dismantle(match, 1);

        MatchObservation next = match.ToBoard();
        MatchBoardPile tower = Assert.Single(next.Piles);
    }

    [Fact]
    public void TryDismantle_NextRound_MatchesPosition()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        Dismantle(match, 2);
        Place(match, 2);
        Dismantle(match, 1);

        MatchObservation next = match.ToBoard();
        MatchBoardPile tower = next.Piles.First();

        Assert.Equal(1, tower.Position);
    }

    [Fact]
    public void TryDismantle_NextRound_MatchesTopCardNumber()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        Dismantle(match, 2);
        Place(match, 2);
        Dismantle(match, 1);

        MatchObservation next = match.ToBoard();
        MatchBoardPile tower = next.Piles.First();

        Assert.Equal(80, tower.TopCardNumber);
    }

    [Fact]
    public void TryDismantle_NextRound_MatchesCardCount()
    {
        MatchRecord match = CreateMatchWithTwoTowersAndEmptyDeck();

        Dismantle(match, 2);
        Place(match, 2);
        Dismantle(match, 1);

        MatchObservation next = match.ToBoard();
        MatchBoardPile tower = next.Piles.First();

        Assert.Equal(1, tower.CardCount);
    }

    [Fact]
    public void ReadBoard_LegacyRound_StartsWithOneTower()
    {
        MatchRecord match = CreateLegacyRound();

        Assert.Single(match.ToBoard().Piles);
    }

    [Fact]
    public void ReadBoard_LegacyRound_UsesFirstLegacyModule()
    {
        MatchRecord match = CreateLegacyRound();

        Assert.Equal(80, match.ToBoard().Piles[0].TopCardNumber);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void TryDismantle_LegacyRound_CreatesConsecutivePositions(int towerCount)
    {
        MatchObservation board = ReadLegacyTowers(towerCount);

        Assert.Equal(Enumerable.Range(1, towerCount), board.Piles.Select(pile => pile.Position));
    }

    [Theory]
    [InlineData(2, 82)]
    [InlineData(3, 84)]
    [InlineData(4, 86)]
    [InlineData(5, 88)]
    [InlineData(6, 90)]
    public void TryDismantle_LegacyRound_DrawsExpectedTopModule(int towerCount, int top)
    {
        MatchObservation board = ReadLegacyTowers(towerCount);

        Assert.Equal(top, board.Piles[^1].TopCardNumber);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public void TryDismantle_LegacyRound_LeavesOneModulePerTower(int towerCount)
    {
        MatchObservation board = ReadLegacyTowers(towerCount);

        Assert.DoesNotContain(board.Piles, pile => pile.CardCount != 1);
    }

    [Fact]
    public void TryDismantle_LegacyRound_MatchesPiles()
    {
        MatchRecord match = CreateLegacyRound();
        for (int count = 2; count <= 6; count++)
        {
            Dismantle(match, 1);
        }

        Dismantle(match, 6);
        MatchObservation capped = match.ToBoard();

        Assert.Equal(6, capped.Piles.Count);
    }

    [Fact]
    public void TryDismantle_LegacyRound_MatchesTopCardNumber()
    {
        MatchRecord match = CreateLegacyRound();
        for (int count = 2; count <= 6; count++)
        {
            Dismantle(match, 1);
        }

        Dismantle(match, 6);
        MatchObservation capped = match.ToBoard();

        Assert.Equal(91, capped.Piles[^1].TopCardNumber);
    }

    [Fact]
    public void TryDismantle_LegacyRound_MatchesRoundNumber()
    {
        MatchRecord match = CreateLegacyRound();
        for (int count = 2; count <= 6; count++)
        {
            Dismantle(match, 1);
        }

        Dismantle(match, 6);
        MatchObservation capped = match.ToBoard();

        Assert.Equal(1, capped.RoundNumber);
    }

    private static MatchRecord CreateLegacyRound()
    {
        return Create(Enumerable.Range(1, 10), Enumerable.Range(11, 10),
            Enumerable.Range(80, 14).ToArray());
    }

    private static MatchObservation ReadLegacyTowers(int towerCount)
    {
        MatchRecord match = CreateLegacyRound();
        for (int count = 2; count <= towerCount; count++)
        {
            Dismantle(match, 1);
        }

        return match.ToBoard();
    }

    [Fact]
    public void TryDismantle_ReturnedCardsRefillDeck_LeavesUnsetTopCardNumber()
    {
        Guid[] players = { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        MatchCreation session = new()
        {
            MatchId = Guid.NewGuid(),
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            InitialHostPlayerId = players[0],
            PlayerIds = players,
            CreatedAtUtc = Now.UtcDateTime
        };
        int[] modules = Enumerable.Range(2, 10).Concat(Enumerable.Range(50, 10))
            .Concat(Enumerable.Range(61, 10)).Concat(new[] { 80, 1, 90 }).ToArray();
        MatchRecord match = new(session, Now, (_ => new MatchDeck(modules), _ => 0, true));
        Dismantle(match, 1);
        Dismantle(match, 2);

        Assert.Null(match.ToBoard().Piles[1].TopCardNumber);
    }

    [Fact]
    public void TryDismantle_ReturnedCardsRefillDeck_ConfirmsIsAccepted()
    {
        Guid[] players = { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        MatchCreation session = new()
        {
            MatchId = Guid.NewGuid(),
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            InitialHostPlayerId = players[0],
            PlayerIds = players,
            CreatedAtUtc = Now.UtcDateTime
        };
        int[] modules = Enumerable.Range(2, 10).Concat(Enumerable.Range(50, 10))
            .Concat(Enumerable.Range(61, 10)).Concat(new[] { 80, 1, 90 }).ToArray();
        MatchRecord match = new(session, Now, (_ => new MatchDeck(modules), _ => 0, true));
        Dismantle(match, 1);
        Dismantle(match, 2);

        Assert.True(match.TryLeaveMatch(players[2], Now).IsAccepted);
    }

    [Fact]
    public void TryDismantle_ReturnedCardsRefillDeck_MatchesPiles()
    {
        Guid[] players = { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        MatchCreation session = new()
        {
            MatchId = Guid.NewGuid(),
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            InitialHostPlayerId = players[0],
            PlayerIds = players,
            CreatedAtUtc = Now.UtcDateTime
        };
        int[] modules = Enumerable.Range(2, 10).Concat(Enumerable.Range(50, 10))
            .Concat(Enumerable.Range(61, 10)).Concat(new[] { 80, 1, 90 }).ToArray();
        MatchRecord match = new(session, Now, (_ => new MatchDeck(modules), _ => 0, true));
        Dismantle(match, 1);
        Dismantle(match, 2);

        _ = match.TryLeaveMatch(players[2], Now).IsAccepted;
        Place(match, 2);
        Dismantle(match, 1);

        MatchObservation after = match.ToBoard();

        Assert.Equal(new[] { 1, 2 }, after.Piles.Select(pile => pile.Position));
    }

    [Fact]
    public void TryDismantle_ReturnedCardsRefillDeck_MatchesTopCardNumberPiles()
    {
        Guid[] players = { Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid() };
        MatchCreation session = new()
        {
            MatchId = Guid.NewGuid(),
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            InitialHostPlayerId = players[0],
            PlayerIds = players,
            CreatedAtUtc = Now.UtcDateTime
        };
        int[] modules = Enumerable.Range(2, 10).Concat(Enumerable.Range(50, 10))
            .Concat(Enumerable.Range(61, 10)).Concat(new[] { 80, 1, 90 }).ToArray();
        MatchRecord match = new(session, Now, (_ => new MatchDeck(modules), _ => 0, true));
        Dismantle(match, 1);
        Dismantle(match, 2);

        _ = match.TryLeaveMatch(players[2], Now).IsAccepted;
        Place(match, 2);
        Dismantle(match, 1);

        MatchObservation after = match.ToBoard();

        Assert.Equal(new int?[] { 61, 62 }, after.Piles.Select(pile => pile.TopCardNumber));
    }

    private static MatchRecord CreateMatchWithTwoTowersAndEmptyDeck()
    {
        MatchRecord match = Create(
            new[] { 2, 4, 40, 41, 42, 43, 44, 45, 46, 47 }, Enumerable.Range(50, 10),
            [80, 1, 90]);
        Dismantle(match, 1);
        return match;
    }

    private static void Dismantle(MatchRecord match, int position)
    {
        MatchObservation board = match.ToBoard();
        MatchDismantle move = new(position, board.Revision);
        MatchDismantleResult result = match.TryDismantle(board.CurrentTurnPlayerId, move, Now);
        if (result != MatchDismantleResult.Applied)
        {
            throw new InvalidOperationException("The dismantle step could not prepare the match.");
        }
    }

    private static void Place(MatchRecord match, int module, int pilePosition = 1)
    {
        MatchObservation board = match.ToBoard();
        MatchPlacement action = new(module, pilePosition, board.Revision);

        if (match.TryPlace(board.CurrentTurnPlayerId, action, Now) != MatchPlacementResult.Applied)
        {
            throw new InvalidOperationException("The placement step could not prepare the match.");
        }
    }

    private static MatchRecord Create(
        IEnumerable<int> firstHand, IEnumerable<int> secondHand, int[] towerAndDeckCards)
    {
        Guid[] players = { Guid.NewGuid(), Guid.NewGuid() };
        MatchCreation session = new()
        {
            MatchId = Guid.NewGuid(),
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            InitialHostPlayerId = players[0],
            PlayerIds = players,
            CreatedAtUtc = Now.UtcDateTime
        };
        int[] modules = firstHand.Concat(secondHand).Concat(towerAndDeckCards).ToArray();
        if (modules.Length != modules.Distinct().Count())
        {
            throw new ArgumentException("The match fixture requires distinct modules.");
        }

        return new MatchRecord(session, Now, (_ => new MatchDeck(modules), _ => 0, true));
    }
}

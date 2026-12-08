using Vertigo.Contracts.Internal;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchPrivateHandTests
{
    private static (InMemoryMatchSessionStarter Game, Guid MatchId, Guid Host, Guid Guest) StartMatch()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid host = Guid.NewGuid();
        Guid guest = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = host,
            PlayerIds = new[] { host, guest }
        };
        return (game, game.StartObserved(request).MatchId, host, guest);
    }

    [Fact]
    public void GetPrivateHand_OwnPlayer_ReturnsHand()
    {
        var state = StartMatch();

        var hand = state.Game.GetPrivateHand(state.MatchId, state.Host);

        Assert.NotNull(hand);
    }

    [Fact]
    public void GetPrivateHand_OwnPlayer_MatchesCards()
    {
        var state = StartMatch();

        var hand = state.Game.GetPrivateHand(state.MatchId, state.Host);

        Assert.Equal(10, hand!.Cards.Count);
    }

    [Fact]
    public void GetPrivateHand_OwnPlayer_MatchesDistinct()
    {
        var state = StartMatch();

        var hand = state.Game.GetPrivateHand(state.MatchId, state.Host);

        Assert.Equal(10, hand!.Cards.Distinct().Count());
    }

    [Fact]
    public void GetPrivateHand_OwnPlayer_ExcludesCards()
    {
        var state = StartMatch();

        var hand = state.Game.GetPrivateHand(state.MatchId, state.Host);
        _ = hand!.Cards.Distinct().Count();

        Assert.DoesNotContain(hand!.Cards, card => card is < 1 or > 100);
    }

    [Fact]
    public void GetPrivateHand_AnotherMatchNonmember_ReturnsNull()
    {
        var state = StartMatch();

        var hand = state.Game.GetPrivateHand(state.MatchId, Guid.NewGuid());

        Assert.Null(hand);
    }

    [Fact]
    public void GetPrivateHand_TwoPlayers_ReturnsFirst()
    {
        var state = StartMatch();

        var first = state.Game.GetPrivateHand(state.MatchId, state.Host);
        _ = state.Game.GetPrivateHand(state.MatchId, state.Guest);

        Assert.NotNull(first);
    }

    [Fact]
    public void GetPrivateHand_TwoPlayers_ReturnsSecond()
    {
        var state = StartMatch();

        _ = state.Game.GetPrivateHand(state.MatchId, state.Host);
        var second = state.Game.GetPrivateHand(state.MatchId, state.Guest);

        Assert.NotNull(second);
    }

    [Fact]
    public void GetPrivateHand_TwoPlayers_LeavesEmptyIntersect()
    {
        var state = StartMatch();

        var first = state.Game.GetPrivateHand(state.MatchId, state.Host);
        var second = state.Game.GetPrivateHand(state.MatchId, state.Guest);

        Assert.Empty(first!.Cards.Intersect(second!.Cards));
    }

    [Fact]
    public void GetPrivateHand_MutatedResponse_ReturnsFirst()
    {
        var state = StartMatch();
        var first = state.Game.GetPrivateHand(state.MatchId, state.Host);

        Assert.NotNull(first);
    }

    [Fact]
    public void GetPrivateHand_MutatedResponse_ReturnsAgain()
    {
        var state = StartMatch();
        var first = state.Game.GetPrivateHand(state.MatchId, state.Host);
        first!.Cards[0] = -1;
        first!.Cards.Clear();

        var again = state.Game.GetPrivateHand(state.MatchId, state.Host);

        Assert.NotNull(again);
    }

    [Fact]
    public void GetPrivateHand_MutatedResponse_MatchesCards()
    {
        var state = StartMatch();
        var first = state.Game.GetPrivateHand(state.MatchId, state.Host);
        first!.Cards[0] = -1;
        first!.Cards.Clear();

        var again = state.Game.GetPrivateHand(state.MatchId, state.Host);

        Assert.Equal(10, again!.Cards.Count);
    }

    [Fact]
    public void GetPrivateHand_MutatedResponse_MatchesAgainCards()
    {
        var state = StartMatch();
        var first = state.Game.GetPrivateHand(state.MatchId, state.Host);
        int original = first!.Cards[0];
        first!.Cards[0] = -1;
        first!.Cards.Clear();

        var again = state.Game.GetPrivateHand(state.MatchId, state.Host);

        Assert.Equal(original, again!.Cards[0]);
    }

    [Fact]
    public void Start_SameLobby_MatchesRepeated()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };
        Guid matchId = game.StartObserved(request).MatchId;
        _ = game.GetPrivateHand(matchId, host);
        Guid repeated = game.StartObserved(request).MatchId;

        _ = game.GetPrivateHand(repeated, host);

        Assert.Equal(matchId, repeated);
    }

    [Fact]
    public void Start_SameLobby_ReturnsBefore()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };
        Guid matchId = game.StartObserved(request).MatchId;
        var before = game.GetPrivateHand(matchId, host);
        Guid repeated = game.StartObserved(request).MatchId;

        _ = game.GetPrivateHand(repeated, host);

        Assert.NotNull(before);
    }

    [Fact]
    public void Start_SameLobby_ReturnsAfter()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };
        Guid matchId = game.StartObserved(request).MatchId;
        _ = game.GetPrivateHand(matchId, host);
        Guid repeated = game.StartObserved(request).MatchId;

        var after = game.GetPrivateHand(repeated, host);

        Assert.NotNull(after);
    }

    [Fact]
    public void Start_SameLobby_MatchesCards()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid host = Guid.NewGuid();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };
        Guid matchId = game.StartObserved(request).MatchId;
        var before = game.GetPrivateHand(matchId, host);
        Guid repeated = game.StartObserved(request).MatchId;

        var after = game.GetPrivateHand(repeated, host);

        Assert.Equal(before!.Cards, after!.Cards);
    }

    [Fact]
    public void GetBoard_AfterDeal_ReturnsBoard()
    {
        var state = StartMatch();

        var board = state.Game.ReadBoard(state.MatchId);

        Assert.NotNull(board);
    }

    [Fact]
    public void GetBoard_AfterDeal_HasOnePiles()
    {
        var state = StartMatch();

        var board = state.Game.ReadBoard(state.MatchId);

        Assert.Single(board!.Piles);
    }

    [Fact]
    public void GetBoard_AfterDeal_ExcludesPiles()
    {
        var state = StartMatch();

        var board = state.Game.ReadBoard(state.MatchId);

        Assert.DoesNotContain(board!.Piles, pile => TestValue.Require(pile.TopCardNumber) is < 1 or > 100);
    }

    [Fact]
    public void GetPrivateHand_AfterReconnect_ReturnsBefore()
    {
        var state = StartMatch();
        var before = state.Game.GetPrivateHand(state.MatchId, state.Guest);
        state.Game.TryDisconnect(state.MatchId, state.Guest);
        state.Game.TryReconnect(state.MatchId, state.Guest);

        _ = state.Game.GetPrivateHand(state.MatchId, state.Guest);

        Assert.NotNull(before);
    }

    [Fact]
    public void GetPrivateHand_AfterReconnect_ReturnsAfter()
    {
        var state = StartMatch();
        _ = state.Game.GetPrivateHand(state.MatchId, state.Guest);
        state.Game.TryDisconnect(state.MatchId, state.Guest);
        state.Game.TryReconnect(state.MatchId, state.Guest);

        var after = state.Game.GetPrivateHand(state.MatchId, state.Guest);

        Assert.NotNull(after);
    }

    [Fact]
    public void GetPrivateHand_AfterReconnect_MatchesCards()
    {
        var state = StartMatch();
        var before = state.Game.GetPrivateHand(state.MatchId, state.Guest);
        state.Game.TryDisconnect(state.MatchId, state.Guest);
        state.Game.TryReconnect(state.MatchId, state.Guest);

        var after = state.Game.GetPrivateHand(state.MatchId, state.Guest);

        Assert.Equal(before!.Cards, after!.Cards);
    }
}

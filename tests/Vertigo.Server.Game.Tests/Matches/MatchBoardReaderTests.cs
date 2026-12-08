using Vertigo.Contracts.Internal;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchBoardReaderTests
{
    [Fact]
    public void GetBoard_AfterStart_ReturnsBoard()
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

        MatchCreation match = game.StartObserved(request);
        var board = game.ReadBoard(match.MatchId);

        Assert.NotNull(board);
    }

    [Fact]
    public void GetBoard_AfterStart_MatchesMatchId()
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

        MatchCreation match = game.StartObserved(request);
        var board = game.ReadBoard(match.MatchId);

        Assert.Equal(match.MatchId, board!.MatchId);
    }

    [Fact]
    public void GetBoard_AfterStart_MatchesRevision()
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

        MatchCreation match = game.StartObserved(request);
        var board = game.ReadBoard(match.MatchId);

        Assert.Equal(1, board!.Revision);
    }

    [Fact]
    public void GetBoard_AfterStart_MatchesPlayers()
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

        MatchCreation match = game.StartObserved(request);
        var board = game.ReadBoard(match.MatchId);

        Assert.Equal(new[] { host, guest }, board!.Players.Select(p => p.PlayerId));
    }

    [Fact]
    public void GetBoard_AfterStart_ExcludesPlayers()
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

        MatchCreation match = game.StartObserved(request);
        var board = game.ReadBoard(match.MatchId);

        Assert.DoesNotContain(board!.Players, p => p.FloorsBuilt != 0);
    }

    [Fact]
    public void GetBoard_AfterStart_HasOnePiles()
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

        MatchCreation match = game.StartObserved(request);
        var board = game.ReadBoard(match.MatchId);

        Assert.Single(board!.Piles);
    }

    [Fact]
    public void GetBoard_AfterStart_ExcludesPiles()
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

        MatchCreation match = game.StartObserved(request);
        var board = game.ReadBoard(match.MatchId);

        Assert.DoesNotContain(board!.Piles, pile => pile.CardCount != 1);
    }

    [Fact]
    public void GetBoard_AfterStart_ExcludesBoardPiles()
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

        MatchCreation match = game.StartObserved(request);
        var board = game.ReadBoard(match.MatchId);

        Assert.DoesNotContain(board!.Piles, pile => TestValue.Require(pile.TopCardNumber) is < 1 or > 100);
    }

    [Fact]
    public void GetBoard_AfterStart_MatchesRoundNumber()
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

        MatchCreation match = game.StartObserved(request);
        var board = game.ReadBoard(match.MatchId);

        Assert.Equal(1, board!.RoundNumber);
    }

    [Fact]
    public void GetBoard_AfterStart_IncludesCurrentTurnPlayerId()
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

        MatchCreation match = game.StartObserved(request);
        var board = game.ReadBoard(match.MatchId);

        Assert.Contains(board!.CurrentTurnPlayerId, request.PlayerIds);
    }

    [Fact]
    public void GetBoard_UnknownMatch_ReturnsNull()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);

        var board = game.ReadBoard(Guid.NewGuid());

        Assert.Null(board);
    }

    [Fact]
    public void GetBoard_ChangedCopy_ReturnsFirst()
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
        var first = game.ReadBoard(matchId);

        Assert.NotNull(first);
    }

    [Fact]
    public void GetBoard_ChangedCopy_ReturnsSecond()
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
        var first = game.ReadBoard(matchId);
        first!.Players[0].FloorsBuilt = 999;
        first!.Players.Clear();

        var second = game.ReadBoard(matchId);

        Assert.NotNull(second);
    }

    [Fact]
    public void GetBoard_ChangedCopy_MatchesPlayers()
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
        var first = game.ReadBoard(matchId);
        first!.Players[0].FloorsBuilt = 999;
        first!.Players.Clear();

        var second = game.ReadBoard(matchId);

        Assert.Equal(2, second!.Players.Count);
    }

    [Fact]
    public void GetBoard_ChangedCopy_MatchesFloorsBuilt()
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
        var first = game.ReadBoard(matchId);
        first!.Players[0].FloorsBuilt = 999;
        first!.Players.Clear();

        var second = game.ReadBoard(matchId);

        Assert.Equal(0, second!.Players[0].FloorsBuilt);
    }
}

using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchInitialBoardTests
{
    [Fact]
    public void GetBoard_AfterStart_BoardReturnsBoard()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid matchId = game.StartObserved(request).MatchId;
        MatchObservation? board = game.ReadBoard(matchId);

        Assert.NotNull(board);
    }

    [Fact]
    public void GetBoard_AfterStart_MatchesRevision()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid matchId = game.StartObserved(request).MatchId;
        MatchObservation? board = game.ReadBoard(matchId);

        Assert.Equal(1, board!.Revision);
    }

    [Fact]
    public void GetBoard_AfterStart_MatchesRoundNumber()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid matchId = game.StartObserved(request).MatchId;
        MatchObservation? board = game.ReadBoard(matchId);

        Assert.Equal(1, board!.RoundNumber);
    }

    [Fact]
    public void GetBoard_AfterStart_IncludesCurrentTurnPlayerId()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid matchId = game.StartObserved(request).MatchId;
        MatchObservation? board = game.ReadBoard(matchId);

        Assert.Contains(board!.CurrentTurnPlayerId, request.PlayerIds);
    }

    [Fact]
    public void GetBoard_AfterStart_MatchesPlayers()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid matchId = game.StartObserved(request).MatchId;
        MatchObservation? board = game.ReadBoard(matchId);

        Assert.Equal(request.PlayerIds, board!.Players.Select(player => player.PlayerId));
    }

    [Fact]
    public void GetBoard_AfterStart_ExcludesPlayers()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid matchId = game.StartObserved(request).MatchId;
        MatchObservation? board = game.ReadBoard(matchId);

        Assert.DoesNotContain(board!.Players, player => player.FloorsBuilt != 0);
    }

    [Fact]
    public void GetBoard_AfterStart_ReturnsBoard()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;

        MatchObservation? board = game.ReadBoard(matchId);

        Assert.NotNull(board);
    }

    [Fact]
    public void GetBoard_AfterStart_HasOnePiles()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;

        MatchObservation? board = game.ReadBoard(matchId);
        MatchBoardPile pile = Assert.Single(board!.Piles);
    }

    [Fact]
    public void GetBoard_AfterStart_MatchesPosition()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;

        MatchObservation? board = game.ReadBoard(matchId);
        MatchBoardPile pile = board!.Piles.First();

        Assert.Equal(1, pile.Position);
    }

    [Fact]
    public void GetBoard_AfterStart_MatchesCardCount()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;

        MatchObservation? board = game.ReadBoard(matchId);
        MatchBoardPile pile = board!.Piles.First();

        Assert.Equal(1, pile.CardCount);
    }

    [Fact]
    public void GetBoard_AfterStart_BoundsRequire()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;

        MatchObservation? board = game.ReadBoard(matchId);
        MatchBoardPile pile = board!.Piles.First();

        Assert.InRange(TestValue.Require(pile.TopCardNumber), 1, 100);
    }

    [Fact]
    public void Start_SixParticipants_PublishesBoard()
    {
        var (game, id, _) = StartSixPlayerMatch();

        MatchObservation? board = game.ReadBoard(id);

        Assert.NotNull(board);
    }

    [Fact]
    public void Start_SixParticipants_DealsOneFoundation()
    {
        var (game, id, _) = StartSixPlayerMatch();

        MatchObservation board = TestValue.Require(game.ReadBoard(id));

        Assert.Single(board.Piles);
    }

    [Fact]
    public void Start_SixParticipants_DealsToEveryPlayer()
    {
        var (game, id, players) = StartSixPlayerMatch();

        MatchPrivateHand?[] hands = players.Select(player => game.GetPrivateHand(id, player)).ToArray();

        Assert.DoesNotContain(hands, hand => hand is null);
    }

    [Fact]
    public void Start_SixParticipants_DealsTenModulesPerPlayer()
    {
        var (game, id, players) = StartSixPlayerMatch();

        int[] counts = players.Select(player => TestValue.Require(game.GetPrivateHand(id, player)).Cards.Count)
            .ToArray();

        Assert.Equal(Enumerable.Repeat(10, players.Length), counts);
    }

    [Fact]
    public void Start_SixParticipants_DoesNotDealDuplicateModules()
    {
        var (game, id, players) = StartSixPlayerMatch();

        int[] dealt = ReadDealtModules(game, id, players);

        Assert.Equal(61, dealt.Distinct().Count());
    }

    [Fact]
    public void Start_SixParticipants_DealsModulesWithinLegalRange()
    {
        var (game, id, players) = StartSixPlayerMatch();

        int[] dealt = ReadDealtModules(game, id, players);

        Assert.DoesNotContain(dealt, module => module is < 1 or > 100);
    }

    private static (InMemoryMatchSessionStarter Game, Guid MatchId, Guid[] Players) StartSixPlayerMatch()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid[] players = Enumerable.Range(0, 6).Select(_ => Guid.NewGuid()).ToArray();
        MatchStartRequest request = new()
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = players[0],
            PlayerIds = players
        };

        return (game, game.StartObserved(request).MatchId, players);
    }

    private static int[] ReadDealtModules(InMemoryMatchSessionStarter game, Guid matchId, Guid[] players)
    {
        MatchObservation board = TestValue.Require(game.ReadBoard(matchId));
        return board.Piles.Select(pile => TestValue.Require(pile.TopCardNumber))
            .Concat(players.SelectMany(player => TestValue.Require(game.GetPrivateHand(matchId, player)).Cards))
            .ToArray();
    }

    [Fact]
    public void Start_SameLobbyRequest_MatchesSecondId()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid firstId = game.StartObserved(request).MatchId;
        _ = game.ReadBoard(firstId);
        Guid secondId = game.StartObserved(request).MatchId;
        _ = game.ReadBoard(secondId);

        Assert.Equal(firstId, secondId);
    }

    [Fact]
    public void Start_SameLobbyRequest_ReturnsInitial()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid firstId = game.StartObserved(request).MatchId;
        MatchObservation? initial = game.ReadBoard(firstId);
        Guid secondId = game.StartObserved(request).MatchId;
        _ = game.ReadBoard(secondId);

        Assert.NotNull(initial);
    }

    [Fact]
    public void Start_SameLobbyRequest_ReturnsBoard()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid firstId = game.StartObserved(request).MatchId;
        _ = game.ReadBoard(firstId);
        Guid secondId = game.StartObserved(request).MatchId;
        MatchObservation? board = game.ReadBoard(secondId);

        Assert.NotNull(board);
    }

    [Fact]
    public void Start_SameLobbyRequest_MatchesCurrentTurnPlayerId()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid firstId = game.StartObserved(request).MatchId;
        MatchObservation? initial = game.ReadBoard(firstId);
        Guid secondId = game.StartObserved(request).MatchId;
        MatchObservation? board = game.ReadBoard(secondId);

        Assert.Equal(initial!.CurrentTurnPlayerId, board!.CurrentTurnPlayerId);
    }

    [Fact]
    public void Start_SameLobbyRequest_MatchesRevision()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid firstId = game.StartObserved(request).MatchId;
        _ = game.ReadBoard(firstId);
        Guid secondId = game.StartObserved(request).MatchId;
        MatchObservation? board = game.ReadBoard(secondId);

        Assert.Equal(1, board!.Revision);
    }

    [Fact]
    public void Start_SameLobbyRequest_MatchesRoundNumber()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();

        Guid firstId = game.StartObserved(request).MatchId;
        _ = game.ReadBoard(firstId);
        Guid secondId = game.StartObserved(request).MatchId;
        MatchObservation? board = game.ReadBoard(secondId);

        Assert.Equal(1, board!.RoundNumber);
    }

    [Fact]
    public void GetBoard_AfterMutatingRead_ReturnsFirst()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;
        MatchObservation? first = game.ReadBoard(matchId);

        Assert.NotNull(first);
    }

    [Fact]
    public void GetBoard_AfterMutatingRead_ReturnsSecond()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;
        MatchObservation? first = game.ReadBoard(matchId);
        first!.Piles[0].Position = 99;
        first!.Piles[0].TopCardNumber = 50;
        first!.Piles[0].CardCount = 10;
        first!.Piles.Clear();
        first!.RoundNumber = 3;
        first!.CurrentTurnPlayerId = Guid.NewGuid();

        MatchObservation? second = game.ReadBoard(matchId);

        Assert.NotNull(second);
    }

    [Fact]
    public void GetBoard_AfterMutatingRead_MatchesRoundNumber()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;
        MatchObservation? first = game.ReadBoard(matchId);
        first!.Piles[0].Position = 99;
        first!.Piles[0].TopCardNumber = 50;
        first!.Piles[0].CardCount = 10;
        first!.Piles.Clear();
        first!.RoundNumber = 3;
        first!.CurrentTurnPlayerId = Guid.NewGuid();

        MatchObservation? second = game.ReadBoard(matchId);

        Assert.Equal(1, second!.RoundNumber);
    }

    [Fact]
    public void GetBoard_AfterMutatingRead_HasOnePiles()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;
        MatchObservation? first = game.ReadBoard(matchId);
        first!.Piles[0].Position = 99;
        first!.Piles[0].TopCardNumber = 50;
        first!.Piles[0].CardCount = 10;
        first!.Piles.Clear();
        first!.RoundNumber = 3;
        first!.CurrentTurnPlayerId = Guid.NewGuid();

        MatchObservation? second = game.ReadBoard(matchId);

        Assert.Single(second!.Piles);
    }

    [Fact]
    public void GetBoard_AfterMutatingRead_MatchesPosition()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;
        MatchObservation? first = game.ReadBoard(matchId);
        first!.Piles[0].Position = 99;
        first!.Piles[0].TopCardNumber = 50;
        first!.Piles[0].CardCount = 10;
        first!.Piles.Clear();
        first!.RoundNumber = 3;
        first!.CurrentTurnPlayerId = Guid.NewGuid();

        MatchObservation? second = game.ReadBoard(matchId);

        Assert.Equal(1, second!.Piles[0].Position);
    }

    [Fact]
    public void GetBoard_AfterMutatingRead_MatchesTopCardNumber()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;
        MatchObservation? first = game.ReadBoard(matchId);
        int? foundation = first!.Piles[0].TopCardNumber;
        first!.Piles[0].Position = 99;
        first!.Piles[0].TopCardNumber = 50;
        first!.Piles[0].CardCount = 10;
        first!.Piles.Clear();
        first!.RoundNumber = 3;
        first!.CurrentTurnPlayerId = Guid.NewGuid();

        MatchObservation? second = game.ReadBoard(matchId);

        Assert.Equal(foundation, second!.Piles[0].TopCardNumber);
    }

    [Fact]
    public void GetBoard_AfterMutatingRead_MatchesCardCount()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        Guid matchId = game.StartObserved(CreateRequest()).MatchId;
        MatchObservation? first = game.ReadBoard(matchId);
        first!.Piles[0].Position = 99;
        first!.Piles[0].TopCardNumber = 50;
        first!.Piles[0].CardCount = 10;
        first!.Piles.Clear();
        first!.RoundNumber = 3;
        first!.CurrentTurnPlayerId = Guid.NewGuid();

        MatchObservation? second = game.ReadBoard(matchId);

        Assert.Equal(1, second!.Piles[0].CardCount);
    }

    [Fact]
    public void GetBoard_DifferentMatches_ChangesSecondId()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest firstRequest = CreateRequest();
        MatchStartRequest secondRequest = CreateRequest();

        Guid firstId = game.StartObserved(firstRequest).MatchId;
        Guid secondId = game.StartObserved(secondRequest).MatchId;
        _ = game.ReadBoard(firstId);
        _ = game.ReadBoard(secondId);

        Assert.NotEqual(firstId, secondId);
    }

    [Fact]
    public void GetBoard_DifferentMatches_ReturnsFirst()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest firstRequest = CreateRequest();
        MatchStartRequest secondRequest = CreateRequest();

        Guid firstId = game.StartObserved(firstRequest).MatchId;
        Guid secondId = game.StartObserved(secondRequest).MatchId;
        MatchObservation? first = game.ReadBoard(firstId);
        _ = game.ReadBoard(secondId);

        Assert.NotNull(first);
    }

    [Fact]
    public void GetBoard_DifferentMatches_ReturnsSecond()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest firstRequest = CreateRequest();
        MatchStartRequest secondRequest = CreateRequest();

        Guid firstId = game.StartObserved(firstRequest).MatchId;
        Guid secondId = game.StartObserved(secondRequest).MatchId;
        _ = game.ReadBoard(firstId);
        MatchObservation? second = game.ReadBoard(secondId);

        Assert.NotNull(second);
    }

    [Fact]
    public void GetBoard_DifferentMatches_IncludesCurrentTurnPlayerId()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest firstRequest = CreateRequest();
        MatchStartRequest secondRequest = CreateRequest();

        Guid firstId = game.StartObserved(firstRequest).MatchId;
        Guid secondId = game.StartObserved(secondRequest).MatchId;
        MatchObservation? first = game.ReadBoard(firstId);
        _ = game.ReadBoard(secondId);

        Assert.Contains(first!.CurrentTurnPlayerId, firstRequest.PlayerIds);
    }

    [Fact]
    public void GetBoard_DifferentMatches_IncludesSecondCurrentTurnPlayerId()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest firstRequest = CreateRequest();
        MatchStartRequest secondRequest = CreateRequest();

        Guid firstId = game.StartObserved(firstRequest).MatchId;
        Guid secondId = game.StartObserved(secondRequest).MatchId;
        _ = game.ReadBoard(firstId);
        MatchObservation? second = game.ReadBoard(secondId);

        Assert.Contains(second!.CurrentTurnPlayerId, secondRequest.PlayerIds);
    }

    [Fact]
    public void GetBoard_DifferentMatches_HasOnePiles()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest firstRequest = CreateRequest();
        MatchStartRequest secondRequest = CreateRequest();

        Guid firstId = game.StartObserved(firstRequest).MatchId;
        Guid secondId = game.StartObserved(secondRequest).MatchId;
        MatchObservation? first = game.ReadBoard(firstId);
        _ = game.ReadBoard(secondId);

        Assert.Single(first!.Piles);
    }

    [Fact]
    public void GetBoard_DifferentMatches_HasOneSecondPiles()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest firstRequest = CreateRequest();
        MatchStartRequest secondRequest = CreateRequest();

        Guid firstId = game.StartObserved(firstRequest).MatchId;
        Guid secondId = game.StartObserved(secondRequest).MatchId;
        _ = game.ReadBoard(firstId);
        MatchObservation? second = game.ReadBoard(secondId);

        Assert.Single(second!.Piles);
    }

    [Fact]
    public void GetBoard_AfterDisconnectAndReconnect_ReturnsInitial()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        Guid matchId = game.StartObserved(request).MatchId;

        MatchObservation? initial = game.ReadBoard(matchId);

        Assert.NotNull(initial);
    }

    [Fact]
    public void GetBoard_AfterDisconnectAndReconnect_ConfirmsTryDisconnect()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        Guid matchId = game.StartObserved(request).MatchId;

        MatchObservation? initial = game.ReadBoard(matchId);
        Guid openingPlayer = initial!.CurrentTurnPlayerId;

        Assert.True(game.TryDisconnect(matchId, openingPlayer));
    }

    [Fact]
    public void GetBoard_AfterDisconnectAndReconnect_MatchesTryReconnect()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        Guid matchId = game.StartObserved(request).MatchId;

        MatchObservation? initial = game.ReadBoard(matchId);
        Guid openingPlayer = initial!.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, openingPlayer);

        Assert.Equal(MatchReconnectResult.Reconnected, game.TryReconnect(matchId, openingPlayer));
    }

    [Fact]
    public void GetBoard_AfterDisconnectAndReconnect_ReturnsBoard()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        Guid matchId = game.StartObserved(request).MatchId;

        MatchObservation? initial = game.ReadBoard(matchId);
        Guid openingPlayer = initial!.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, openingPlayer);
        _ = game.TryReconnect(matchId, openingPlayer);
        MatchObservation? board = game.ReadBoard(matchId);

        Assert.NotNull(board);
    }

    [Fact]
    public void GetBoard_AfterDisconnectAndReconnect_MatchesRoundNumber()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        Guid matchId = game.StartObserved(request).MatchId;

        MatchObservation? initial = game.ReadBoard(matchId);
        Guid openingPlayer = initial!.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, openingPlayer);
        _ = game.TryReconnect(matchId, openingPlayer);
        MatchObservation? board = game.ReadBoard(matchId);

        Assert.Equal(1, board!.RoundNumber);
    }

    [Fact]
    public void GetBoard_AfterDisconnectAndReconnect_MatchesCurrentTurnPlayerId()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        Guid matchId = game.StartObserved(request).MatchId;

        MatchObservation? initial = game.ReadBoard(matchId);
        Guid openingPlayer = initial!.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, openingPlayer);
        _ = game.TryReconnect(matchId, openingPlayer);
        MatchObservation? board = game.ReadBoard(matchId);

        Assert.Equal(openingPlayer, board!.CurrentTurnPlayerId);
    }

    [Fact]
    public void GetBoard_AfterDisconnectAndReconnect_MatchesRevision()
    {
        InMemoryMatchSessionStarter game = new(TimeProvider.System);
        MatchStartRequest request = CreateRequest();
        Guid matchId = game.StartObserved(request).MatchId;

        MatchObservation? initial = game.ReadBoard(matchId);
        Guid openingPlayer = initial!.CurrentTurnPlayerId;
        _ = game.TryDisconnect(matchId, openingPlayer);
        _ = game.TryReconnect(matchId, openingPlayer);
        MatchObservation? board = game.ReadBoard(matchId);

        Assert.Equal(1, board!.Revision);
    }

    private static MatchStartRequest CreateRequest()
    {
        Guid host = Guid.NewGuid();
        return new MatchStartRequest
        {
            LobbyInstanceId = Guid.NewGuid(),
            LobbyCode = "ABC234",
            HostPlayerId = host,
            PlayerIds = new[] { host, Guid.NewGuid() }
        };
    }
}

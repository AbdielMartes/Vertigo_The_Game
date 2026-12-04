using System.ServiceModel;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.CrossCutting.Security.Interfaces;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class MatchRecoveryNetTcpTests
{
    [Fact]
    public async Task ProcessExpiredMatchTurns_WhenJournalWriteFails_RetriesAndProcessesOtherMatches()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(storage.FullName);
            ControlledClock clock = new();
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal, clock: clock);
            (string firstCode, string firstToken, MatchObservation first) = StartGuestMatch(server);
            (string secondCode, string secondToken, MatchObservation second) = StartGuestMatch(server);
            clock.Now = TestValue.Require(first.TurnDeadlineUtc);
            string matchPath = Path.Combine(storage.FullName, "matches-v1", first.MatchId.ToString("N"));
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);
            LobbyService lobbies = server.Services.GetRequiredService<LobbyService>();

            lobbies.ProcessExpiredMatchTurns();

            Assert.Equal(first.Revision, server.Channel.ReadBoard(firstCode, firstToken).Revision);
            Assert.True(server.Channel.ReadBoard(secondCode, secondToken).Revision > second.Revision);
            Directory.Delete(blocked);
            lobbies.ProcessExpiredMatchTurns();

            Assert.True(server.Channel.ReadBoard(firstCode, firstToken).Revision > first.Revision);
            Assert.Single(Directory.GetFiles(matchPath, "*.event.json"));
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    private static (string Code, string Token, MatchObservation Board) StartGuestMatch(LobbyHarness server)
    {
        string host = server.RegisterPlayer().Token;
        string player = server.Guests.Create().Token;
        ILobbyService lobby = server.Channel;
        string code = lobby.CreateLobby(true, 2, host);
        lobby.JoinLobby(code, player);
        lobby.SetReady(code, true, host);
        lobby.SetReady(code, true, player);
        lobby.StartMatch(code, host);
        return (code, host, lobby.ReadBoard(code, host));
    }

    private sealed class ControlledClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RestoresBothOriginalHandsAndTurn()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            await VerifyRestartAsync(storage.FullName);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    private static async Task VerifyRestartAsync(string directory)
    {
        await using SqliteConnection database = new("Data Source=:memory:");
        await database.OpenAsync();
        string guestToken;
        string revokedGuestToken;
        string registeredToken;
        string code;
        MatchObservation saved;
        MatchPrivateHand guestHand;
        MatchPrivateHand registeredHand;
        MatchRead baseline;

        using (RecoveryDirectory journal = new(directory))
        await using (LobbyHarness before = await LobbyHarness.StartAsync(database, journal))
        {
            AuthenticatedSession guest = before.Guests.Create();
            guestToken = guest.Token;
            revokedGuestToken = before.Guests.Create().Token;
            ITokenGenerator tokens = before.Services.GetRequiredService<ITokenGenerator>();
            Assert.True(before.Guests.Revoke(tokens.HashSessionToken(revokedGuestToken)));
            registeredToken = before.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
            ILobbyService lobby = before.Channel;
            code = lobby.CreateLobby(true, 2, registeredToken);
            lobby.JoinLobby(code, guestToken);
            lobby.SetReady(code, true, guestToken);
            lobby.SetReady(code, true, registeredToken);
            lobby.StartMatch(code, registeredToken);

            MatchObservation first = lobby.ReadBoard(code, guestToken);
            string openingToken = first.CurrentTurnPlayerId == guest.PlayerId ? guestToken : registeredToken;
            MatchRead initial = lobby.ReadMatch(code, openingToken);
            saved = AdvanceTurn(lobby, (first, code), openingToken);
            VerifyChangedBoard(lobby, (code, openingToken), initial);
            baseline = lobby.ReadMatch(code, guestToken);
            guestHand = lobby.GetMatchPrivateHand(code, guestToken);
            registeredHand = lobby.GetMatchPrivateHand(code, registeredToken);
        }

        using RecoveryDirectory retained = new(directory);
        await using LobbyHarness after = await LobbyHarness.StartAsync(database, retained);
        ILobbyService restored = after.Channel;
        FaultException<ServiceFault> revoked = Assert.Throws<FaultException<ServiceFault>>(
            () => restored.GetCurrentLobby(revokedGuestToken));
        Assert.Equal(ServiceErrorCodes.Unauthorized, revoked.Detail.ErrorCode);
        Assert.True(restored.GetPreparation(code, registeredToken).IsSuspended);
        Assert.Null(restored.ReadBoard(code, registeredToken).TurnDeadlineUtc);
        string newGuest = after.Guests.Create().Token;
        FaultException<ServiceFault> denied = Assert.Throws<FaultException<ServiceFault>>(
            () => restored.ReconnectMatch(Access(code, saved.MatchId, newGuest)));
        Assert.Equal(ServiceErrorCodes.LobbyNotFound, denied.Detail.ErrorCode);
        restored.ReconnectMatch(Access(code, saved.MatchId, guestToken));
        restored.ReconnectMatch(Access(code, saved.MatchId, registeredToken));

        MatchSyncUpdate delta = restored.GetMatchUpdate(new MatchSyncRequest
        {
            MatchId = saved.MatchId,
            LobbyCode = code,
            SessionToken = guestToken,
            Known = MatchReads.Describe(baseline)
        });
        Assert.Null(delta.BaseRevision);
        Assert.NotEqual(MatchReads.Describe(baseline).Instance, delta.Cursor?.Instance);
        Assert.NotNull(delta.Piles);
        Assert.NotNull(delta.Hand);
        MatchRead received = MatchReads.Apply(delta, baseline, guestHand.PlayerId);
        MatchObservation board = received.Board;
        AssertHand(guestHand, TestValue.Require(received.Hand));
        Assert.Equal(saved.MatchId, board.MatchId);
        Assert.Equal(saved.CurrentTurnPlayerId, board.CurrentTurnPlayerId);
        Assert.Equal(saved.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)),
            board.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)));
        Assert.InRange(TestValue.Require(board.TurnDeadlineUtc) - TestValue.Require(board.ServerTimeUtc),
            TimeSpan.FromSeconds(25), TimeSpan.FromSeconds(30));
        Assert.Empty(restored.GetPreparation(code, registeredToken).DisconnectedPlayerIds);
        AssertHand(guestHand, restored.GetMatchPrivateHand(code, guestToken));
        AssertHand(registeredHand, restored.GetMatchPrivateHand(code, registeredToken));
    }

    private static void VerifyChangedBoard(ILobbyService lobby, (string Code, string Token) access,
        MatchRead before)
    {
        MatchSyncUpdate update = lobby.GetMatchUpdate(new MatchSyncRequest
        {
            MatchId = before.Board.MatchId,
            LobbyCode = access.Code,
            SessionToken = access.Token,
            Known = MatchReads.Describe(before)
        });

        Assert.NotNull(update.Piles);
        Assert.NotNull(update.RecentMoves);
        MatchRead merged = MatchReads.Apply(update, before, TestValue.Require(before.Hand).PlayerId);
        MatchObservation full = lobby.ReadBoard(access.Code, access.Token);
        Assert.Equal(full.Revision, merged.Board.Revision);
        Assert.Equal(full.CurrentTurnPlayerId, merged.Board.CurrentTurnPlayerId);
        Assert.Equal(full.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)),
            merged.Board.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount)));
        AssertHand(lobby.GetMatchPrivateHand(access.Code, access.Token), TestValue.Require(merged.Hand));
    }

    private static MatchObservation AdvanceTurn(ILobbyService lobby, (MatchObservation Board, string Code) match,
        string token)
    {
        MatchObservation board = match.Board;
        int top = TestValue.Require(board.Piles[0].TopCardNumber);
        int card = lobby.GetMatchPrivateHand(match.Code, token).Cards
            .FirstOrDefault(number => number > top && number - top <= 10);
        MatchActionReceipt receipt;
        if (card > 0)
        {
            receipt = lobby.PlaceMatchCard(new MatchPlaceRequest
            {
                LobbyCode = match.Code,
                SessionToken = token,
                CardNumber = card,
                ExpectedRevision = board.Revision,
                PilePosition = 1
            });
        }
        else
        {
            receipt = lobby.DismantleMatchTower(new MatchDismantleRequest
            {
                LobbyCode = match.Code,
                SessionToken = token,
                PilePosition = 1,
                ExpectedRevision = board.Revision
            });
        }

        MatchObservation result = lobby.ReadBoard(match.Code, token);
        Assert.Equal((result.MatchId, result.Revision), (receipt.MatchId, receipt.Revision));
        Assert.True(result.Revision > board.Revision);
        return result;
    }

    private static MatchPresenceRequest Access(string code, Guid matchId, string token)
    {
        return new MatchPresenceRequest { LobbyCode = code, MatchId = matchId, SessionToken = token };
    }

    private static void AssertHand(MatchPrivateHand expected, MatchPrivateHand actual)
    {
        Assert.Equal(expected.PlayerId, actual.PlayerId);
        Assert.Equal(expected.Cards, actual.Cards);
    }
}

using System.ServiceModel;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Internal;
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
    public async Task ProcessExpiredMatchTurns_WhenJournalWriteFails_MatchesRevision()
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
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ProcessExpiredMatchTurns_WhenJournalWriteFails_ConfirmsRevision()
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

            Assert.True(server.Channel.ReadBoard(secondCode, secondToken).Revision > second.Revision);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ProcessExpiredMatchTurns_WhenJournalWriteFails_ConfirmsReadBoardRevision()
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
            Directory.Delete(blocked);
            lobbies.ProcessExpiredMatchTurns();

            Assert.True(server.Channel.ReadBoard(firstCode, firstToken).Revision > first.Revision);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task ProcessExpiredMatchTurns_WhenJournalWriteFails_HasOneGetFiles()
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
            Directory.Delete(blocked);
            lobbies.ProcessExpiredMatchTurns();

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
    public async Task ReconnectMatch_AfterRestart_RevokesGuestInOriginalHost()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.True(trace.WasGuestRevoked);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RejectsRevokedGuestWithTypedFault()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.IsType<FaultException<ServiceFault>>(trace.RevokedFault);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RejectsRevokedGuestAsUnauthorized()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(ServiceErrorCodes.Unauthorized, ErrorCode(trace.RevokedFault));
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_SuspendsUntilParticipantsReturn()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.True(trace.WasSuspended);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_PausesTurnClockWhileSuspended()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Null(trace.SuspendedDeadline);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RejectsNewGuestWithTypedFault()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.IsType<FaultException<ServiceFault>>(trace.OutsiderFault);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RejectsNewGuestAsMissingLobby()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(ServiceErrorCodes.LobbyNotFound, ErrorCode(trace.OutsiderFault));
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RequestsFullBoardWhenCursorIsStale()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Null(trace.Delta.BaseRevision);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_IssuesNewCursorInstance()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.NotEqual(MatchReads.Describe(trace.Baseline).Instance, trace.Delta.Cursor?.Instance);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_ReturnsPilesInFullUpdate()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.NotNull(trace.Delta.Piles);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_ReturnsPrivateHandInFullUpdate()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.NotNull(trace.Delta.Hand);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_IdentifiesSecondRegisteredHandInFullUpdate()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.SavedSecondRegisteredHand.PlayerId, trace.Recovered.Hand?.PlayerId);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RestoresSecondRegisteredCardsInFullUpdate()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.SavedSecondRegisteredHand.Cards, TestValue.Require(trace.Recovered.Hand).Cards);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RestoresOriginalMatchIdentity()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.Saved.MatchId, trace.Recovered.Board.MatchId);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RestoresOriginalTurnOwner()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.Saved.CurrentTurnPlayerId, trace.Recovered.Board.CurrentTurnPlayerId);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RestoresOriginalPiles()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(ReadPiles(trace.Saved), ReadPiles(trace.Recovered.Board));
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RestartsTurnClock()
    {
        RestartObservation trace = await ReadRestartAsync();

        TimeSpan remaining = TestValue.Require(trace.Recovered.Board.TurnDeadlineUtc)
            - TestValue.Require(trace.Recovered.Board.ServerTimeUtc);

        Assert.InRange(remaining, TimeSpan.FromSeconds(40), TimeSpan.FromSeconds(45));
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_ClearsDisconnectedParticipants()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Empty(trace.DisconnectedPlayers);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_IdentifiesSecondRegisteredHand()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.SavedSecondRegisteredHand.PlayerId, trace.SecondRegisteredHand.PlayerId);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RestoresSecondRegisteredCards()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.SavedSecondRegisteredHand.Cards, trace.SecondRegisteredHand.Cards);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_IdentifiesRegisteredPlayersHand()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.SavedRegisteredHand.PlayerId, trace.RegisteredHand.PlayerId);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RestoresRegisteredPlayersCards()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.SavedRegisteredHand.Cards, trace.RegisteredHand.Cards);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RecordsChangedPilesBeforeRestart()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.NotNull(trace.Change.Update.Piles);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RecordsRecentMovesBeforeRestart()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.NotNull(trace.Change.Update.RecentMoves);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_MergesRevisionBeforeRestart()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.Change.Full.Revision, trace.Change.Merged.Board.Revision);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_MergesTurnOwnerBeforeRestart()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.Change.Full.CurrentTurnPlayerId, trace.Change.Merged.Board.CurrentTurnPlayerId);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_MergesPilesBeforeRestart()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(ReadPiles(trace.Change.Full), ReadPiles(trace.Change.Merged.Board));
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_MergesPrivateOwnerBeforeRestart()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.Change.FullHand.PlayerId, trace.Change.Merged.Hand?.PlayerId);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_MergesPrivateCardsBeforeRestart()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.Change.FullHand.Cards, TestValue.Require(trace.Change.Merged.Hand).Cards);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RecordsMatchingReceiptIdentity()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.Saved.MatchId, trace.Receipt.MatchId);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_RecordsMatchingReceiptRevision()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.Equal(trace.Saved.Revision, trace.Receipt.Revision);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestart_AdvancesRevisionBeforeRestart()
    {
        RestartObservation trace = await ReadRestartAsync();

        Assert.True(trace.Saved.Revision > trace.OriginalRevision);
    }

    [Fact]
    public async Task ReconnectMatch_AfterCompletedRound_RestoresAccumulatedScores()
    {
        RestartObservation trace = await ReadRestartAsync(closeRound: true);
        IEnumerable<int> original = trace.Saved.Players.OrderBy(player => player.PlayerId)
            .Select(player => player.GlobalFloors);
        IEnumerable<int> restored = trace.Recovered.Board.Players.OrderBy(player => player.PlayerId)
            .Select(player => player.GlobalFloors);

        Assert.Equal(original, restored);
    }

    [Fact]
    public async Task ReconnectMatch_AfterCompletedRound_RestoresRoundBonus()
    {
        RestartObservation trace = await ReadRestartAsync(closeRound: true);
        MatchRoundSummary original = trace.Saved.RoundSummaries.Single();
        MatchRoundSummary restored = trace.Recovered.Board.RoundSummaries.Single();

        Assert.Equal(original.Players.OrderBy(player => player.PlayerId).Select(player => player.BonusFloors),
            restored.Players.OrderBy(player => player.PlayerId).Select(player => player.BonusFloors));
    }

    private static async Task<RestartObservation> ReadRestartAsync(bool closeRound = false)
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            return await ReadRestartAsync(storage.FullName, closeRound);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task ReconnectMatch_AfterGuestInvalidationWithOneRegisteredPlayer_RejectsRecovery(bool closeRound)
    {
        GuestRestartObservation trace = await ReadGuestRestartAsync(1, closeRound);

        Assert.Equal(ServiceErrorCodes.LobbyNotFound, ErrorCode(trace.HostFault));
    }

    [Fact]
    public async Task RecoverMatch_AfterGuestInvalidationFollowingClosedRound_LeavesNoStatisticsPending()
    {
        GuestRestartObservation trace = await ReadGuestRestartAsync(1, closeRound: true);

        Assert.Empty(trace.PendingResults);
    }

    [Fact]
    public async Task ReconnectMatch_AfterRestartWithLegacyCredential_RejectsOriginalGuest()
    {
        GuestRestartObservation trace = await ReadGuestRestartAsync(2);

        Assert.Equal(ServiceErrorCodes.Unauthorized, ErrorCode(trace.GuestFault));
    }

    [Fact]
    public async Task ReconnectMatch_AfterGuestInvalidationWithTwoRegisteredPlayers_ContinuesWithRegisteredPlayers()
    {
        GuestRestartObservation trace = await ReadGuestRestartAsync(2);

        Assert.Equal(2, trace.Board?.Players.Count);
    }

    private static async Task<GuestRestartObservation> ReadGuestRestartAsync(int registeredCount,
        bool closeRound = false)
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        await using SqliteConnection database = new("Data Source=:memory:");
        await database.OpenAsync();
        try
        {
            GuestRestartRoom room = await WriteGuestRestartRoomAsync(storage.FullName, database,
                (registeredCount, closeRound));
            using RecoveryDirectory journal = new(storage.FullName);
            await using LobbyHarness after = await LobbyHarness.StartAsync(database, journal);
            ILobbyService lobby = after.Channel;

            Exception? guestFault = Record.Exception(() => lobby.ReconnectMatch(
                Access(room.Code, room.MatchId, room.GuestToken)));
            Exception? hostFault = Record.Exception(() => lobby.ReconnectMatch(
                Access(room.Code, room.MatchId, room.HostToken)));
            MatchObservation? board = null;
            if (room.SecondToken is { } secondToken)
            {
                lobby.ReconnectMatch(Access(room.Code, room.MatchId, secondToken));
                board = lobby.ReadBoard(room.Code, room.HostToken);
            }

            return new GuestRestartObservation
            {
                HostFault = hostFault, GuestFault = guestFault, Board = board,
                PendingResults = after.Services.GetRequiredService<ICompletedMatchSource>().GetPendingResults(16)
            };
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    private static async Task<GuestRestartRoom> WriteGuestRestartRoomAsync(string directory,
        SqliteConnection database, (int RegisteredCount, bool CloseRound) scenario)
    {
        (int registeredCount, bool closeRound) = scenario;
        using RecoveryDirectory journal = new(directory);
        await using LobbyHarness before = await LobbyHarness.StartAsync(database, journal);
        string host = before.RegisterPlayer().Token;
        AuthenticatedSession guest = before.Guests.Create();
        ITokenGenerator tokens = before.Services.GetRequiredService<ITokenGenerator>();
        string legacyFile = Path.Combine(directory, "guests-v1", tokens.HashSessionToken(guest.Token) + ".json");
        RecoveryDirectory.Write(legacyFile, new { guest.PlayerId, guest.Username, guest.ExpiresAt });
        string? second = registeredCount == 2 ? before.RegisterPlayer().Token : null;
        ILobbyService lobby = before.Channel;
        string code = lobby.CreateLobby(true, registeredCount + 1, host);
        lobby.JoinLobby(code, guest.Token);
        if (second is not null)
        {
            lobby.JoinLobby(code, second);
            lobby.SetReady(code, true, second);
        }

        lobby.SetReady(code, true, guest.Token);
        lobby.SetReady(code, true, host);
        Guid matchId = lobby.StartMatch(code, host).MatchId;
        if (closeRound)
        {
            CloseFirstRound(lobby, (code, guest.Token, host), lobby.ReadBoard(code, host));
        }

        return new GuestRestartRoom
        {
            Code = code, MatchId = matchId, HostToken = host, GuestToken = guest.Token, SecondToken = second
        };
    }

    private sealed record GuestRestartRoom
    {
        internal required string Code { get; init; }
        internal required Guid MatchId { get; init; }
        internal required string HostToken { get; init; }
        internal required string GuestToken { get; init; }
        internal string? SecondToken { get; init; }
    }

    private sealed record GuestRestartObservation
    {
        internal Exception? HostFault { get; init; }
        internal Exception? GuestFault { get; init; }
        internal MatchObservation? Board { get; init; }
        internal required IReadOnlyList<CompletedMatch> PendingResults { get; init; }
    }

    private static async Task<RestartObservation> ReadRestartAsync(string directory, bool closeRound)
    {
        await using SqliteConnection database = new("Data Source=:memory:");
        await database.OpenAsync();
        string secondToken;
        string revokedSecondToken;
        string registeredToken;
        string code;
        MatchObservation saved;
        MatchPrivateHand secondHand;
        MatchPrivateHand registeredHand;
        MatchRead baseline;
        bool wasRevoked;
        BoardChange change;
        MatchActionReceipt receipt;
        long originalRevision;

        using (RecoveryDirectory journal = new(directory))
        await using (LobbyHarness before = await LobbyHarness.StartAsync(database, journal))
        {
            AuthenticatedSession second = before.RegisterPlayer();
            secondToken = second.Token;
            revokedSecondToken = before.Guests.Create().Token;
            ITokenGenerator tokens = before.Services.GetRequiredService<ITokenGenerator>();
            wasRevoked = before.Guests.Revoke(tokens.HashSessionToken(revokedSecondToken));
            registeredToken = before.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
            ILobbyService lobby = before.Channel;
            code = lobby.CreateLobby(true, 2, registeredToken);
            lobby.JoinLobby(code, secondToken);
            lobby.SetReady(code, true, secondToken);
            lobby.SetReady(code, true, registeredToken);
            lobby.StartMatch(code, registeredToken);

            MatchObservation first = lobby.ReadBoard(code, secondToken);
            string openingToken = first.CurrentTurnPlayerId == second.PlayerId ? secondToken : registeredToken;
            MatchRead initial = lobby.ReadMatch(code, openingToken);
            (saved, receipt) = AdvanceTurn(lobby, (first, code), openingToken);
            originalRevision = first.Revision;
            change = ReadChangedBoard(lobby, (code, openingToken), initial);
            if (closeRound)
            {
                saved = CloseFirstRound(lobby, (code, secondToken, registeredToken), saved);
            }
            baseline = lobby.ReadMatch(code, secondToken);
            secondHand = lobby.GetMatchPrivateHand(code, secondToken);
            registeredHand = lobby.GetMatchPrivateHand(code, registeredToken);
        }

        using RecoveryDirectory retained = new(directory);
        await using LobbyHarness after = await LobbyHarness.StartAsync(database, retained);
        ILobbyService restored = after.Channel;
        Exception? revoked = Record.Exception(() => restored.GetCurrentLobby(revokedSecondToken));
        bool suspended = restored.GetPreparation(code, registeredToken).IsSuspended;
        DateTimeOffset? suspendedTurn = restored.ReadBoard(code, registeredToken).TurnDeadlineUtc;
        string newGuest = after.Guests.Create().Token;
        Exception? denied = Record.Exception(() => restored.ReconnectMatch(Access(code, saved.MatchId, newGuest)));
        restored.ReconnectMatch(Access(code, saved.MatchId, secondToken));
        restored.ReconnectMatch(Access(code, saved.MatchId, registeredToken));

        MatchSyncUpdate delta = restored.GetMatchUpdate(new MatchSyncRequest
        {
            MatchId = saved.MatchId,
            LobbyCode = code,
            SessionToken = secondToken,
            Known = MatchReads.Describe(baseline)
        });
        MatchRead received = MatchReads.Apply(delta, baseline, secondHand.PlayerId);
        return new RestartObservation
        {
            WasGuestRevoked = wasRevoked,
            RevokedFault = revoked,
            OutsiderFault = denied,
            WasSuspended = suspended,
            SuspendedDeadline = suspendedTurn,
            OriginalRevision = originalRevision,
            Change = change,
            Receipt = receipt,
            Saved = saved,
            Baseline = baseline,
            Delta = delta,
            Recovered = received,
            SavedSecondRegisteredHand = secondHand,
            SavedRegisteredHand = registeredHand,
            SecondRegisteredHand = restored.GetMatchPrivateHand(code, secondToken),
            RegisteredHand = restored.GetMatchPrivateHand(code, registeredToken),
            DisconnectedPlayers = restored.GetPreparation(code, registeredToken).DisconnectedPlayerIds.ToArray()
        };
    }

    private static MatchObservation CloseFirstRound(ILobbyService lobby,
        (string Code, string SecondToken, string RegisteredToken) room, MatchObservation board)
    {
        const int TurnLimit = 300;
        Guid second = lobby.GetMatchPrivateHand(room.Code, room.SecondToken).PlayerId;
        for (int turn = 0; turn < TurnLimit && board.RoundSummaries.Count == 0; turn++)
        {
            string token = board.CurrentTurnPlayerId == second ? room.SecondToken : room.RegisteredToken;
            board = AdvanceTurn(lobby, (board, room.Code), token).Board;
        }

        if (board.RoundSummaries.Count == 0)
        {
            throw new InvalidOperationException("The recovery fixture did not finish the first round.");
        }

        return board;
    }

    private static BoardChange ReadChangedBoard(ILobbyService lobby, (string Code, string Token) access,
        MatchRead before)
    {
        MatchSyncUpdate update = lobby.GetMatchUpdate(new MatchSyncRequest
        {
            MatchId = before.Board.MatchId,
            LobbyCode = access.Code,
            SessionToken = access.Token,
            Known = MatchReads.Describe(before)
        });

        MatchRead merged = MatchReads.Apply(update, before, TestValue.Require(before.Hand).PlayerId);
        MatchObservation full = lobby.ReadBoard(access.Code, access.Token);
        return new BoardChange
        {
            Update = update,
            Merged = merged,
            Full = full,
            FullHand = lobby.GetMatchPrivateHand(access.Code, access.Token)
        };
    }

    private static (MatchObservation Board, MatchActionReceipt Receipt) AdvanceTurn(
        ILobbyService lobby, (MatchObservation Board, string Code) match,
        string token)
    {
        MatchObservation board = match.Board;
        List<int> cards = lobby.GetMatchPrivateHand(match.Code, token).Cards;
        (int Position, int Card) placement = (from pile in board.Piles
            from card in cards
            where pile.TopCardNumber is int top && MatchModuleRules.CanPlace(top, card)
            select (pile.Position, card)).FirstOrDefault();
        MatchBoardPile? tower = board.Piles.FirstOrDefault(pile => pile.TopCardNumber.HasValue);
        MatchActionReceipt receipt;
        if (placement.Card > 0)
        {
            receipt = lobby.PlaceMatchCard(new MatchPlaceRequest
            {
                LobbyCode = match.Code,
                SessionToken = token,
                CardNumber = placement.Card,
                ExpectedRevision = board.Revision,
                PilePosition = placement.Position
            });
        }
        else if (tower is not null)
        {
            receipt = lobby.DismantleMatchTower(new MatchDismantleRequest
            {
                LobbyCode = match.Code,
                SessionToken = token,
                PilePosition = tower.Position,
                ExpectedRevision = board.Revision
            });
        }
        else
        {
            receipt = lobby.RecycleMatchModule(new MatchRecycleRequest
            {
                LobbyCode = match.Code,
                SessionToken = token,
                MatchId = board.MatchId,
                CardNumber = cards.Max(),
                ExpectedRevision = board.Revision
            });
        }

        MatchObservation result = lobby.ReadBoard(match.Code, token);
        return (result, receipt);
    }

    private static string? ErrorCode(Exception? exception)
    {
        return (exception as FaultException<ServiceFault>)?.Detail.ErrorCode;
    }

    private static IEnumerable<(int? TopCard, int CardCount)> ReadPiles(MatchObservation board)
    {
        return board.Piles.Select(pile => (pile.TopCardNumber, pile.CardCount));
    }

    private sealed record RestartObservation
    {
        public required bool WasGuestRevoked { get; init; }
        public required Exception? RevokedFault { get; init; }
        public required Exception? OutsiderFault { get; init; }
        public required bool WasSuspended { get; init; }
        public required DateTimeOffset? SuspendedDeadline { get; init; }
        public required long OriginalRevision { get; init; }
        public required BoardChange Change { get; init; }
        public required MatchActionReceipt Receipt { get; init; }
        public required MatchObservation Saved { get; init; }
        public required MatchRead Baseline { get; init; }
        public required MatchSyncUpdate Delta { get; init; }
        public required MatchRead Recovered { get; init; }
        public required MatchPrivateHand SavedSecondRegisteredHand { get; init; }
        public required MatchPrivateHand SavedRegisteredHand { get; init; }
        public required MatchPrivateHand SecondRegisteredHand { get; init; }
        public required MatchPrivateHand RegisteredHand { get; init; }
        public required Guid[] DisconnectedPlayers { get; init; }
    }

    private sealed record BoardChange
    {
        public required MatchSyncUpdate Update { get; init; }
        public required MatchRead Merged { get; init; }
        public required MatchObservation Full { get; init; }
        public required MatchPrivateHand FullHand { get; init; }
    }

    private static MatchPresenceRequest Access(string code, Guid matchId, string token)
    {
        return new MatchPresenceRequest { LobbyCode = code, MatchId = matchId, SessionToken = token };
    }
}

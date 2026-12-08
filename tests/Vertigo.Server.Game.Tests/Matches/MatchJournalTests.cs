using System.Text.Json;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Implementations;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Game.Matches.Recovery;
using Vertigo.Testing;

namespace Vertigo.Server.Game.Tests.Matches;

public sealed class MatchJournalTests
{
    public static TheoryData<string, string> HistoricalFlags => new()
    {
        { "CurrentRules", """{"CurrentRules":true}""" },
        { "SpecialActions", """{"SpecialActions":true}""" },
        { "UpgradeNextRound", """{"UpgradeNextRound":true}""" },
        { "UpgradeSpecialActions", """{"UpgradeSpecialActions":true}""" },
        { "Available", """{"Available":true,"ObservedAt":"2026-01-01T00:00:00Z"}""" }
    };

    [Theory]
    [MemberData(nameof(HistoricalFlags))]
    public void Deserialize_HistoricalFlag_RestoresValue(string member, string json)
    {
        object entry = ReadLegacyEntry(member, json);

        bool isEnabled = member switch
        {
            "CurrentRules" => ((MatchJournal.Header)entry).HasCurrentRules,
            "SpecialActions" => ((MatchJournal.Header)entry).HasSpecialActions,
            "UpgradeNextRound" => ((MatchJournal.Commit)entry).HasNextRoundUpgrade,
            "UpgradeSpecialActions" => ((MatchJournal.Commit)entry).HasSpecialActionsUpgrade,
            _ => ((MatchInfrastructureChange)entry).IsAvailable
        };

        Assert.True(isEnabled);
    }

    [Theory]
    [MemberData(nameof(HistoricalFlags))]
    public void Serialize_RestoredFlag_WritesHistoricalName(string member, string json)
    {
        object entry = ReadLegacyEntry(member, json);

        using JsonDocument written = JsonDocument.Parse(JsonSerializer.Serialize(entry));

        Assert.True(written.RootElement.GetProperty(member).GetBoolean());
    }

    private static object ReadLegacyEntry(string member, string json)
    {
        return member switch
        {
            "CurrentRules" or "SpecialActions" => JsonSerializer.Deserialize<MatchJournal.Header>(json)
                ?? throw new InvalidDataException(),
            "UpgradeNextRound" or "UpgradeSpecialActions" => JsonSerializer.Deserialize<MatchJournal.Commit>(json)
                ?? throw new InvalidDataException(),
            _ => JsonSerializer.Deserialize<MatchInfrastructureChange>(json)
        };
    }

    [Fact]
    public void TryExpireTurn_WriteFails_LeavesUnsetTryExpireTurn()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            _ = MatchReads.Observe(original).Board;
            _ = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));

            Assert.Null(game.TryExpireTurn(matchId));
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_LeavesEmptyGetFiles()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            _ = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);

            Assert.Empty(Directory.GetFiles(matchPath, "*.event.json"));
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_ConfirmsFailure()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            MatchObservation before = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);
            _ = Directory.GetFiles(matchPath, "*.event.json");
            clock.Now = TestValue.Require(before.TurnDeadlineUtc);
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);

            Exception? failure = Record.Exception(() => game.TryExpireTurn(matchId));

            Assert.True(failure is IOException or UnauthorizedAccessException);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_LeavesUnsetBaseRevision()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            MatchObservation before = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);
            _ = Directory.GetFiles(matchPath, "*.event.json");
            clock.Now = TestValue.Require(before.TurnDeadlineUtc);
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);

            _ = Record.Exception(() => game.TryExpireTurn(matchId));
            MatchSyncUpdate restored = TestValue.Require(game.ReadUpdate(matchId, host, original.Cursor));

            Assert.Null(restored.BaseRevision);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_ChangesInstance()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            MatchObservation before = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);
            _ = Directory.GetFiles(matchPath, "*.event.json");
            clock.Now = TestValue.Require(before.TurnDeadlineUtc);
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);

            _ = Record.Exception(() => game.TryExpireTurn(matchId));
            MatchSyncUpdate restored = TestValue.Require(game.ReadUpdate(matchId, host, original.Cursor));

            Assert.NotEqual(TestValue.Require(original.Cursor).Instance, TestValue.Require(restored.Cursor).Instance);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_MatchesTurn()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            MatchObservation before = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);
            _ = Directory.GetFiles(matchPath, "*.event.json");
            clock.Now = TestValue.Require(before.TurnDeadlineUtc);
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);

            _ = Record.Exception(() => game.TryExpireTurn(matchId));
            MatchSyncUpdate restored = TestValue.Require(game.ReadUpdate(matchId, host, original.Cursor));

            Assert.Equal(TestValue.Require(original.Cursor).Turn, TestValue.Require(restored.Cursor).Turn);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_MatchesPresence()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            MatchObservation before = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);
            _ = Directory.GetFiles(matchPath, "*.event.json");
            clock.Now = TestValue.Require(before.TurnDeadlineUtc);
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);

            _ = Record.Exception(() => game.TryExpireTurn(matchId));
            MatchSyncUpdate restored = TestValue.Require(game.ReadUpdate(matchId, host, original.Cursor));

            Assert.Equal(TestValue.Require(original.Cursor).Presence, TestValue.Require(restored.Cursor).Presence);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_MatchesRevision()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            MatchObservation before = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);
            _ = Directory.GetFiles(matchPath, "*.event.json");
            clock.Now = TestValue.Require(before.TurnDeadlineUtc);
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);

            _ = Record.Exception(() => game.TryExpireTurn(matchId));
            MatchSyncUpdate restored = TestValue.Require(game.ReadUpdate(matchId, host, original.Cursor));
            MatchObservation afterFailure = MatchReads.Observe(restored).Board;

            Assert.Equal(before.Revision, afterFailure.Revision);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_MatchesCurrentTurnPlayerId()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            MatchObservation before = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);
            _ = Directory.GetFiles(matchPath, "*.event.json");
            clock.Now = TestValue.Require(before.TurnDeadlineUtc);
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);

            _ = Record.Exception(() => game.TryExpireTurn(matchId));
            MatchSyncUpdate restored = TestValue.Require(game.ReadUpdate(matchId, host, original.Cursor));
            MatchObservation afterFailure = MatchReads.Observe(restored).Board;

            Assert.Equal(before.CurrentTurnPlayerId, afterFailure.CurrentTurnPlayerId);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_LeavesEmptyDirectoryGetFiles()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            MatchObservation before = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);
            _ = Directory.GetFiles(matchPath, "*.event.json");
            clock.Now = TestValue.Require(before.TurnDeadlineUtc);
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);

            _ = Record.Exception(() => game.TryExpireTurn(matchId));
            MatchSyncUpdate restored = TestValue.Require(game.ReadUpdate(matchId, host, original.Cursor));
            _ = MatchReads.Observe(restored).Board;

            Assert.Empty(Directory.GetFiles(matchPath, "*.event.json"));
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_MatchesTryExpireTurn()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            MatchObservation before = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);
            _ = Directory.GetFiles(matchPath, "*.event.json");
            clock.Now = TestValue.Require(before.TurnDeadlineUtc);
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);

            _ = Record.Exception(() => game.TryExpireTurn(matchId));
            MatchSyncUpdate restored = TestValue.Require(game.ReadUpdate(matchId, host, original.Cursor));
            _ = MatchReads.Observe(restored).Board;
            _ = Directory.GetFiles(matchPath, "*.event.json");

            Directory.Delete(blocked);

            Assert.Equal(before.CurrentTurnPlayerId, game.TryExpireTurn(matchId));
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    [Fact]
    public void TryExpireTurn_WriteFails_HasOneGetFiles()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory directory = new(storage.FullName);
            ControlledClock clock = new();
            InMemoryMatchSessionStarter game = new(clock, directory);
            Guid host = Guid.NewGuid();
            Guid matchId = game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;

            MatchSyncUpdate original = TestValue.Require(game.ReadUpdate(matchId, host, null));
            MatchObservation before = MatchReads.Observe(original).Board;
            string matchPath = Path.Combine(storage.FullName, "matches-v1", matchId.ToString("N"));
            _ = game.TryExpireTurn(matchId);
            _ = Directory.GetFiles(matchPath, "*.event.json");
            clock.Now = TestValue.Require(before.TurnDeadlineUtc);
            string blocked = Path.Combine(matchPath, "0000000001.event.json.pending");
            Directory.CreateDirectory(blocked);

            _ = Record.Exception(() => game.TryExpireTurn(matchId));
            MatchSyncUpdate restored = TestValue.Require(game.ReadUpdate(matchId, host, original.Cursor));
            _ = MatchReads.Observe(restored).Board;
            _ = Directory.GetFiles(matchPath, "*.event.json");

            Directory.Delete(blocked);
            _ = game.TryExpireTurn(matchId);

            Assert.Single(Directory.GetFiles(matchPath, "*.event.json"));
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    private sealed class ControlledClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }
}

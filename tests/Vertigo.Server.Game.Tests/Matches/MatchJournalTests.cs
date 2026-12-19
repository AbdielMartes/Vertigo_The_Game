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

    [Theory]
    [InlineData("start.json", "")]
    [InlineData("start.json", "{\"Session\":")]
    [InlineData("0000000001.event.json", "invalid")]
    [InlineData("0000000001.event.json", "{}")]
    [InlineData("start.json.pending", "{\"Session\":")]
    [InlineData("0000000001.event.json.pending", "{\"Entry\":")]
    public void Recover_InterruptedOrInvalidJournal_KeepsOtherMatchReadable(string file, string contents)
    {
        using TemporaryJournal fixture = new();
        Guid otherHost = Guid.NewGuid();
        Guid otherMatch = fixture.Start(otherHost);
        string matchPath = fixture.MatchPath;
        if (file == "start.json.pending")
        {
            File.Delete(Path.Combine(matchPath, "start.json"));
        }
        File.WriteAllText(Path.Combine(matchPath, file), contents);

        InMemoryMatchSessionStarter recovered = new(fixture.Clock, fixture.Directory);
        Guid[] readable = new[] { (fixture.MatchId, fixture.Host), (otherMatch, otherHost) }
            .Where(match => recovered.ReadUpdate(match.Item1, match.Item2, null) is not null)
            .Select(match => match.Item1).ToArray();

        Guid[] expected = file == "0000000001.event.json.pending" ? [fixture.MatchId, otherMatch] : [otherMatch];
        Assert.Equal(expected, readable);
    }

    [Theory]
    [InlineData("")]
    [InlineData("tru")]
    [InlineData("false")]
    public void AreStatisticsRecorded_InvalidMarker_ReturnsFalse(string contents)
    {
        using TemporaryJournal fixture = new();
        MatchJournal journal = new(fixture.Directory);
        string marker = Path.Combine(fixture.MatchPath, "statistics-recorded.json");
        File.WriteAllText(marker, contents);

        bool isRecorded = journal.AreStatisticsRecorded(fixture.MatchId);

        Assert.False(isRecorded);
    }

    [Fact]
    public void TryExpireTurn_WhenWriteAndReplayFail_DoesNotPublishUndurableBoard()
    {
        using TemporaryJournal fixture = new();
        MatchSyncUpdate original = TestValue.Require(fixture.Game.ReadUpdate(fixture.MatchId, fixture.Host, null));
        fixture.Clock.Now = TestValue.Require(MatchReads.Observe(original).Board.TurnDeadlineUtc);
        File.WriteAllText(Path.Combine(fixture.MatchPath, "0000000001.event.json"), "invalid");
        Directory.CreateDirectory(Path.Combine(fixture.MatchPath, "0000000001.event.json.pending"));

        _ = Record.Exception(() => fixture.Game.TryExpireTurn(fixture.MatchId));
        MatchSyncUpdate? next = fixture.Game.ReadUpdate(fixture.MatchId, fixture.Host, original.Cursor);

        Assert.Null(next);
    }

    [Fact]
    public void Open_ReadOnlyRecoveryDirectory_RejectsTheHostLease()
    {
        if (OperatingSystem.IsWindows())
        {
            return;
        }

        DirectoryInfo root = Directory.CreateTempSubdirectory();
        try
        {
            File.SetUnixFileMode(root.FullName, UnixFileMode.UserRead | UnixFileMode.UserExecute);

            Exception? error = Record.Exception(() =>
            {
                using RecoveryDirectory journal = new(root.FullName);
            });

            Assert.IsType<UnauthorizedAccessException>(error);
        }
        finally
        {
            File.SetUnixFileMode(root.FullName, UnixFileMode.UserRead | UnixFileMode.UserWrite
                | UnixFileMode.UserExecute);
            root.Delete(recursive: true);
        }
    }

    private sealed class TemporaryJournal : IDisposable
    {
        private readonly DirectoryInfo _storage = System.IO.Directory.CreateTempSubdirectory();

        internal RecoveryDirectory Directory { get; }
        internal ControlledClock Clock { get; } = new();
        internal InMemoryMatchSessionStarter Game { get; }
        internal Guid Host { get; } = Guid.NewGuid();
        internal Guid MatchId { get; }
        internal string MatchPath => Path.Combine(_storage.FullName, "matches-v1", MatchId.ToString("N"));

        internal TemporaryJournal()
        {
            Directory = new RecoveryDirectory(_storage.FullName);
            Game = new InMemoryMatchSessionStarter(Clock, Directory);
            MatchId = Start(Host);
        }

        internal Guid Start(Guid host)
        {
            return Game.StartObserved(new MatchStartRequest
            {
                HostPlayerId = host,
                LobbyCode = "TESTAB",
                LobbyInstanceId = Guid.NewGuid(),
                PlayerIds = new[] { host, Guid.NewGuid() }
            }).MatchId;
        }

        public void Dispose()
        {
            Directory.Dispose();
            _storage.Delete(recursive: true);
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

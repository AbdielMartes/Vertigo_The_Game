using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using Vertigo.Contracts.Internal;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.Game.Matches.Models;

namespace Vertigo.Server.Game.Matches.Recovery;

internal sealed class MatchJournal
{

    private const string StartFile = "start.json";
    private const string StatisticsFile = "statistics-recorded.json";
    private const string FormatDirectory = "matches-v1";
    private static readonly EventId InvalidAcknowledgmentEvent = new(2217, "InvalidStatisticsAcknowledgment");
    private readonly string _root;

    public MatchJournal(RecoveryDirectory directory)
    {
        _root = Path.Combine(directory.Root, FormatDirectory);
        Directory.CreateDirectory(_root);
    }

    public IEnumerable<Guid> ReadStartedMatchIds()
    {
        return Directory.EnumerateDirectories(_root)
            .Select(Path.GetFileName)
            .Where(name => Guid.TryParseExact(name, "N", out Guid id) && id.ToString("N") == name)
            .Select(name => Guid.ParseExact(name!, "N"));
    }

    public Header? ReadHeader(Guid matchId)
    {
        Header header;
        try
        {
            header = RecoveryDirectory.Read<Header>(Path.Combine(MatchPath(matchId), StartFile));
        }
        catch (FileNotFoundException)
        {
            // Only the temporary file may exist if the start was interrupted.
            return null;
        }
        catch (ArgumentException ex)
        {
            throw new InvalidDataException("Invalid match recovery header.", ex);
        }

        ValidateHeader(header, matchId);
        return header;
    }

    public void Start(Header header)
    {
        RecoveryDirectory.Write(Path.Combine(MatchPath(header.Session.MatchId), StartFile), header);
    }

    public void Append(Guid matchId, int sequence, Commit commit)
    {
        RecoveryDirectory.Write(Path.Combine(MatchPath(matchId), EventName(sequence)), commit);
    }

    public bool AreStatisticsRecorded(Guid matchId, ILogger? logger = null)
    {
        bool isRecorded;
        try
        {
            using FileStream stream = File.OpenRead(Path.Combine(MatchPath(matchId), StatisticsFile));
            isRecorded = JsonSerializer.Deserialize<bool>(stream);
            if (!isRecorded)
            {
                throw new InvalidDataException("Invalid statistics acknowledgment.");
            }
        }
        catch (FileNotFoundException)
        {
            isRecorded = false;
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException)
        {
            logger?.LogWarning(InvalidAcknowledgmentEvent, ex,
                "Ignoring invalid statistics acknowledgment for match {MatchId}.", matchId);
            isRecorded = false;
        }

        return isRecorded;
    }

    public void AcknowledgeStatistics(Guid matchId)
    {
        RecoveryDirectory.Write(Path.Combine(MatchPath(matchId), StatisticsFile), true, overwrite: true);
    }

    public IEnumerable<Commit> ReadEvents(Guid matchId)
    {
        int sequence = 0;
        foreach (string path in Directory.EnumerateFiles(MatchPath(matchId), "*.event.json")
            .OrderBy(path => path, StringComparer.Ordinal))
        {
            if (Path.GetFileName(path) != EventName(++sequence))
            {
                throw new InvalidDataException("A match recovery event is missing.");
            }

            Commit commit = RecoveryDirectory.Read<Commit>(path);
            if (commit.Entry?.Action is null)
            {
                throw new InvalidDataException("Missing match recovery action.");
            }

            yield return commit;
        }
    }

    private static void ValidateHeader(Header header, Guid matchId)
    {
        MatchCreation? session = header.Session;
        if (session?.MatchId != matchId || session.LobbyInstanceId == Guid.Empty
            || string.IsNullOrWhiteSpace(session.LobbyCode)
            || !MatchRecord.HasValidPlayers(session.PlayerIds, session.InitialHostPlayerId)
            || header.Lobby is { } lobby && (lobby.Members is null || lobby.Members.Any(member => member is null)))
        {
            throw new InvalidDataException("Invalid match recovery header.");
        }
    }

    public static MatchRecord CreateRecord(Header header)
    {
        MatchRandom random = new(header.Seed);
        MatchRules rules = (header.HasCurrentRules, header.HasSpecialActions) switch
        {
            (true, true) => MatchRules.SpecialActions,
            (true, false) => MatchRules.ExpandedBoard,
            _ => MatchRules.Legacy
        };
        return new MatchRecord(header.Session, header.Session.CreatedAtUtc, (random.CreateDeck, random.Next, rules,
            header.HasIndependentTurnClock))
        {
            Lobby = header.Lobby
        };
    }

    public static void Apply(MatchRecord record, Entry entry)
    {
        if (!ApplyPlayerAction(record, entry))
        {
            ApplyLifecycleEvent(record, entry);
        }
    }

    private static string EventName(int sequence)
    {
        return sequence.ToString("D10", CultureInfo.InvariantCulture) + ".event.json";
    }

    private string MatchPath(Guid matchId)
    {
        return Path.Combine(_root, matchId.ToString("N"));
    }

    private static bool ApplyPlayerAction(MatchRecord record, Entry entry)
    {
        Action action = entry.Action;
        DateTimeOffset now = entry.Time;
        Guid player = action.PlayerId;
        bool applied = true;
        switch (action.Kind)
        {
            case nameof(record.TryPlace): record.TryPlace(player, Read<MatchPlacement>(action), now); break;
            case nameof(record.TryUseMasterPlan): record.TryUseMasterPlan(
                player,
                Read<MatchMasterPlan>(action),
                now); break;
            case nameof(record.TryDismantle): record.TryDismantle(player, Read<MatchDismantle>(action), now); break;
            case nameof(record.TryVoteToExpel): record.ReplayExpulsionVote(
                player,
                Read<MatchExpulsionVote>(action),
                now); break;
            case nameof(record.TryRecycle): record.TryRecycle(player, Read<MatchRecycle>(action), now); break;
            case nameof(record.TryInvert): record.TryInvert(player, Read<MatchInversion>(action), now); break;
            case nameof(record.TryConfirmPresence): record.TryConfirmPresence(player, now); break;
            default: applied = false; break;
        }

        return applied;
    }

    private static void ApplyLifecycleEvent(MatchRecord record, Entry entry)
    {
        Action action = entry.Action;
        DateTimeOffset now = entry.Time;
        Guid player = action.PlayerId;
        switch (action.Kind)
        {
            case nameof(record.TryLeaveMatch):
                record.TryLeaveMatch(player, now, ReadOptional<bool>(action).GetValueOrDefault(true));
                break;
            case nameof(record.TryExpireTurn):
                record.TryExpireTurn(now, ReadOptional<DateTimeOffset>(action));
                break;
            case nameof(record.SetInfrastructureAvailability):
                MatchInfrastructureChange change = Read<MatchInfrastructureChange>(action);
                record.SetInfrastructureAvailability(change.IsAvailable, change.ObservedAt, now);
                break;
            case nameof(record.TrySetConnected): record.TrySetConnected(player, false, now); break;
            case nameof(record.TryReconnect): record.TryReconnect(player, now); break;
            case nameof(record.TryTransition): record.TryTransition(Read<MatchLifecycleStatus>(action), now); break;
            case nameof(record.PauseForRecovery):
                record.PauseForRecovery(now, ReadOptional<bool>(action).GetValueOrDefault());
                break;
            case nameof(record.TryInvalidateGuestsForRestart): record.TryInvalidateGuestsForRestart(now); break;
            default: throw new InvalidDataException("Unknown match recovery event.");
        }
    }

    private static T? ReadOptional<T>(Action action) where T : struct
    {
        return action.Payload.HasValue ? Read<T>(action) : null;
    }

    private static T Read<T>(Action action)
    {
        return action.Payload is JsonElement data
            ? data.Deserialize<T>() ?? throw new InvalidDataException("Invalid match event payload.")
            : throw new InvalidDataException("Missing match event payload.");
    }
    internal sealed record Header(MatchCreation Session, RecoverableLobby? Lobby, Guid Seed)
    {
        [JsonPropertyName("CurrentRules")]
        public bool HasCurrentRules { get; init; }
        [JsonPropertyName("SpecialActions")]
        public bool HasSpecialActions { get; init; }

        // Headers without this flag replay using the original deadlines.
        public bool HasIndependentTurnClock { get; init; }
    }
    internal sealed record Action(string Kind, Guid PlayerId, JsonElement? Payload = null);
    internal sealed record Entry(DateTimeOffset Time, Action Action);
    internal sealed record Commit(Entry Entry, long BoardRevision, long LifecycleRevision)
    {
        [JsonPropertyName("UpgradeNextRound")]
        public bool HasNextRoundUpgrade { get; init; }
        [JsonPropertyName("UpgradeSpecialActions")]
        public bool HasSpecialActionsUpgrade { get; init; }
        [JsonPropertyName("EarlyResultRules")]
        public bool HasEarlyResultRules { get; init; }
    }
}

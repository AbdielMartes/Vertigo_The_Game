using System.Text.Json;
using System.ServiceModel;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.Game.Matches.Models;
using Vertigo.Server.Host.Matches;
using Vertigo.Server.Matchmaking.Lobbies.Services;
using Vertigo.Server.Matchmaking.Tests.Transport;
using Vertigo.Server.PlayerManagement.Authentication.Interfaces;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.PlayerManagement.Statistics;
using Vertigo.Testing;
using Xunit.Abstractions;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed partial class MatchSyncLongGameNetTcpTests
{
    private const int RoundCount = 3;
    private const int TurnLimit = 600;
    private readonly ITestOutputHelper _output;

    public MatchSyncLongGameNetTcpTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_StartsWithAllParticipants(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.Equal(playerCount, game.OpeningCount);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_KeepsEveryRoundParticipant(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.Equal(Enumerable.Repeat(playerCount, RoundCount), game.RoundParticipants);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_CompletesMatch(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.Equal(MatchEndReason.Completed, game.Final.EndReason);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_ExposesUpdateDuringThirdRound(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.True(game.ThirdRoundTransfer);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_CompletesThreeRounds(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.Equal(RoundCount, game.Final.RoundSummaries.Count);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_KeepsEveryFinalParticipant(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.Equal(playerCount, game.Final.Players.Count);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_TracksEachPlayerCursor(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.Equal(playerCount, game.Baselines.Count);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_SynchronizesEveryFinalRevision(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.DoesNotContain(game.Baselines, read => read.Board.Revision != game.Final.Revision);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_PreservesMatchIdentity(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.DoesNotContain(game.Transfers, item => item.States.Merged.Board.MatchId != game.MatchId);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_UsesRequestedBaseRevision(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.DoesNotContain(game.Transfers, item => item.Reader.Baseline != item.Replies.Delta.BaseRevision);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_IdentifiesRecipientInEveryRepresentation(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Guid[] expected = game.Transfers.SelectMany(item => Enumerable.Repeat(item.Reader.PlayerId, 4)).ToArray();
        Guid[] actual = game.Transfers.SelectMany(item => new[]
        {
            item.Replies.Full.PlayerId, item.Replies.Delta.PlayerId,
            item.Reader.PrivateHand.PlayerId, item.Replies.Unchanged.PlayerId
        }).ToArray();

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_KeepsPrivateHandAtBoardRevision(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.DoesNotContain(game.Transfers,
            item => item.States.Merged.Board.Revision != item.Reader.PrivateHand.Revision);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_ReconcilesBoardAcrossRepresentations(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        string[] expected = game.Transfers.SelectMany(item => new[]
        {
            JsonSerializer.Serialize(item.States.Expected.Board), JsonSerializer.Serialize(item.States.Merged.Board)
        }).ToArray();
        string[] actual = game.Transfers.SelectMany(item => new[]
        {
            JsonSerializer.Serialize(item.States.Merged.Board), JsonSerializer.Serialize(item.States.SameRevision.Board)
        }).ToArray();

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_ReconcilesOnlyTheAuthorizedPrivateHand(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        string[] expected = game.Transfers.SelectMany(item =>
            Enumerable.Repeat(JsonSerializer.Serialize(item.Reader.PrivateHand), 3)).ToArray();
        string[] actual = game.Transfers.SelectMany(item => new[]
        {
            JsonSerializer.Serialize(item.States.Expected.Hand), JsonSerializer.Serialize(item.States.Merged.Hand),
            JsonSerializer.Serialize(item.States.SameRevision.Hand)
        }).ToArray();

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_KeepsRevisionWhenNothingChanged(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        long?[] expected = game.Transfers.SelectMany(item =>
            Enumerable.Repeat<long?>(item.States.Merged.Board.Revision, 2)).ToArray();
        long?[] actual = game.Transfers.SelectMany(item => new long?[]
        {
            item.Replies.Unchanged.BaseRevision, item.Replies.Unchanged.Revision
        }).ToArray();

        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_OmitsAllIncrementalGroupsWhenNothingChanged(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        object?[] groups = game.Transfers.SelectMany(item => new object?[]
        {
            item.Replies.Unchanged.Piles, item.Replies.Unchanged.Players,
            item.Replies.Unchanged.RecentMoves, item.Replies.Unchanged.Rounds,
            item.Replies.Unchanged.Presence, item.Replies.Unchanged.Voting,
            item.Replies.Unchanged.Turn, item.Replies.Unchanged.Hand
        }).ToArray();

        Assert.DoesNotContain(groups, group => group is not null);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_TransfersFewerBytesWhenNothingChanged(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);

        Assert.DoesNotContain(game.Transfers, item => item.Sizes.Unchanged >= item.Sizes.Full);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    [InlineData(6)]
    public async Task GetMatchUpdate_ThreeRounds_KeepsEveryWireMessageWithinReceiveQuota(int playerCount)
    {
        var game = await ReadLongMatchAsync(playerCount);
        var sizes = game.Transfers.Select(item => item.Sizes.LargestMessage).Append(game.ReceiptBytes);

        Assert.DoesNotContain(sizes, size => size >= NetTcpLimits.MaxReceivedMessageSize);
    }

    [Fact]
    public async Task GetMatchUpdate_CompletedMatch_ReportsExactlyOneBonusPerHandClosure()
    {
        var game = await ReadLongMatchAsync(2);
        IEnumerable<int> bonuses = game.Final.RoundSummaries.Select(round =>
            round.Players.Sum(player => player.BonusFloors));
        IEnumerable<int> expected = game.Final.RoundSummaries.Select(round =>
            round.ClosedByPlayerId.HasValue ? 10 : 0);

        Assert.Equal(expected, bonuses);
    }

    [Fact]
    public async Task GetMatchUpdate_CompletedMatch_AssignsEveryBonusToItsCloser()
    {
        var game = await ReadLongMatchAsync(2);
        IEnumerable<Guid?> recipients = game.Final.RoundSummaries.Select(round =>
            round.Players.Where(player => player.BonusFloors != 0).Select(player => (Guid?)player.PlayerId)
                .SingleOrDefault());
        IEnumerable<Guid?> closers = game.Final.RoundSummaries.Select(round => round.ClosedByPlayerId);

        Assert.Equal(closers, recipients);
    }

    private async Task<(int OpeningCount, List<int> RoundParticipants, MatchObservation Final, bool ThirdRoundTransfer,
        IReadOnlyCollection<MatchRead> Baselines, Guid MatchId, List<TransferObservation> Transfers, long ReceiptBytes)>
        ReadLongMatchAsync(int playerCount)
    {
        await using LobbyHarness server =
            await LobbyHarness.StartAsync(clock: new FixedClock(DateTimeOffset.UnixEpoch));
        using PlayerChannels players = new(server, playerCount);
        MatchIdentity match = players.StartMatch();
        Dictionary<Guid, MatchRead> baselines = ReadInitialStates(players, match);
        MatchObservation board = baselines[players.Host.Session.PlayerId].Board;
        int openingCount = board.Players.Count;
        List<int> roundParticipants = [];
        List<TransferObservation> transfers = [];
        ReadUpdates(players, match, (baselines, transfers));
        bool measuredThirdRoundTurn = false;
        long receiptBytes = 0;

        for (int turn = 0; turn < TurnLimit && board.EndReason == MatchEndReason.None; turn++)
        {
            PlayerChannel active = players.For(board.CurrentTurnPlayerId);
            int completedRounds = board.RoundSummaries.Count;
            (board, MatchActionReceipt receipt) = PlayTurnWithReceipt(active, match.LobbyCode, board);
            if (board.RoundSummaries.Count > completedRounds)
            {
                ReadUpdates(players, match, (baselines, transfers));
                roundParticipants.Add(board.RoundSummaries[^1].Players.Count);
            }
            else if (!measuredThirdRoundTurn && completedRounds == RoundCount - 1)
            {
                ReadUpdates(players, match, (baselines, transfers));
                receiptBytes = BinaryPayloadSize.Measure(receipt);
                _output.WriteLine($"Turn response, {playerCount} players: {receiptBytes} binary XML bytes.");
                measuredThirdRoundTurn = true;
            }
        }

        return (openingCount, roundParticipants, board, measuredThirdRoundTurn, baselines.Values,
            match.MatchId, transfers, receiptBytes);
    }

    private static Dictionary<Guid, MatchRead> ReadInitialStates(PlayerChannels players, MatchIdentity match)
    {
        Dictionary<Guid, MatchRead> states = new();
        foreach (PlayerChannel player in players.All)
        {
            Guid playerId = player.Session.PlayerId;
            MatchSyncUpdate update = player.Channel.GetMatchUpdate(Request(match, player.Session));
            states.Add(playerId, MatchReads.Apply(update, null, playerId));
        }

        return states;
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveMatch_Abandonment_MatchesRoundSummaries(bool roundClosed)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        string token = players.Host.Session.Token;
        MatchObservation active = players.Host.Channel.ReadBoard(match.LobbyCode, token);
        for (int turn = 0; roundClosed && turn < TurnLimit && active.RoundSummaries.Count == 0; turn++)
        {
            active = PlayTurn(players.For(active.CurrentTurnPlayerId), match.LobbyCode, active);
        }

        Assert.Equal(roundClosed ? 1 : 0, active.RoundSummaries.Count);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveMatch_Abandonment_ConfirmsLeft(bool roundClosed)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        PlayerChannel guest = players.All[1];
        string token = players.Host.Session.Token;
        MatchObservation active = players.Host.Channel.ReadBoard(match.LobbyCode, token);
        for (int turn = 0; roundClosed && turn < TurnLimit && active.RoundSummaries.Count == 0; turn++)
        {
            active = PlayTurn(players.For(active.CurrentTurnPlayerId), match.LobbyCode, active);
        }

        bool left = guest.Channel.LeaveMatch(new MatchLeaveRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = guest.Session.Token
        });

        Assert.True(left);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveMatch_Abandonment_MatchesEndReason(bool roundClosed)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        PlayerChannel guest = players.All[1];
        string token = players.Host.Session.Token;
        MatchObservation active = players.Host.Channel.ReadBoard(match.LobbyCode, token);
        for (int turn = 0; roundClosed && turn < TurnLimit && active.RoundSummaries.Count == 0; turn++)
        {
            active = PlayTurn(players.For(active.CurrentTurnPlayerId), match.LobbyCode, active);
        }

        _ = guest.Channel.LeaveMatch(new MatchLeaveRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = guest.Session.Token
        });
        MatchObservation board = players.Host.Channel.ReadBoard(match.LobbyCode, token);

        Assert.Equal(MatchEndReason.Abandonment, board.EndReason);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveMatch_Abandonment_MatchesWinnerIds(bool roundClosed)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        PlayerChannel guest = players.All[1];
        string token = players.Host.Session.Token;
        MatchObservation active = players.Host.Channel.ReadBoard(match.LobbyCode, token);
        for (int turn = 0; roundClosed && turn < TurnLimit && active.RoundSummaries.Count == 0; turn++)
        {
            active = PlayTurn(players.For(active.CurrentTurnPlayerId), match.LobbyCode, active);
        }

        _ = guest.Channel.LeaveMatch(new MatchLeaveRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = guest.Session.Token
        });
        MatchObservation board = players.Host.Channel.ReadBoard(match.LobbyCode, token);

        Assert.Equal(roundClosed ? new[] { players.Host.Session.PlayerId } : Array.Empty<Guid>(), board.WinnerIds);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveMatch_Abandonment_MatchesFinalPosition(bool roundClosed)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        PlayerChannel guest = players.All[1];
        string token = players.Host.Session.Token;
        MatchObservation active = players.Host.Channel.ReadBoard(match.LobbyCode, token);
        for (int turn = 0; roundClosed && turn < TurnLimit && active.RoundSummaries.Count == 0; turn++)
        {
            active = PlayTurn(players.For(active.CurrentTurnPlayerId), match.LobbyCode, active);
        }

        _ = guest.Channel.LeaveMatch(new MatchLeaveRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = guest.Session.Token
        });
        MatchObservation board = players.Host.Channel.ReadBoard(match.LobbyCode, token);
        _ = roundClosed ? new[] { players.Host.Session.PlayerId } : Array.Empty<Guid>();

        Assert.Equal(roundClosed ? 1 : null, board.Players.First().FinalPosition);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveMatch_Abandonment_HasOnePlayers(bool roundClosed)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        PlayerChannel guest = players.All[1];
        string token = players.Host.Session.Token;
        MatchObservation active = players.Host.Channel.ReadBoard(match.LobbyCode, token);
        for (int turn = 0; roundClosed && turn < TurnLimit && active.RoundSummaries.Count == 0; turn++)
        {
            active = PlayTurn(players.For(active.CurrentTurnPlayerId), match.LobbyCode, active);
        }

        _ = guest.Channel.LeaveMatch(new MatchLeaveRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = guest.Session.Token
        });
        MatchObservation board = players.Host.Channel.ReadBoard(match.LobbyCode, token);
        _ = roundClosed ? new[] { players.Host.Session.PlayerId } : Array.Empty<Guid>();

        Assert.Single(board.Players);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveMatch_Abandonment_QueuesStatisticsOnlyAfterClosedRound(bool roundClosed)
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        PlayerChannel guest = players.All[1];
        string token = players.Host.Session.Token;
        MatchObservation active = players.Host.Channel.ReadBoard(match.LobbyCode, token);
        for (int turn = 0; roundClosed && turn < TurnLimit && active.RoundSummaries.Count == 0; turn++)
        {
            active = PlayTurn(players.For(active.CurrentTurnPlayerId), match.LobbyCode, active);
        }

        _ = guest.Channel.LeaveMatch(new MatchLeaveRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = guest.Session.Token
        });
        _ = players.Host.Channel.ReadBoard(match.LobbyCode, token);
        IReadOnlyList<CompletedMatch> pending = server.Services.GetRequiredService<ICompletedMatchSource>()
            .GetPendingResults(16);

        Assert.Equal(roundClosed ? 1 : 0, pending.Count);
    }

    [Fact]
    public async Task LeaveMatch_GuestWinsByRemaining_RegisteredDepartureDoesNotBecomeAVictory()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        CloseFirstRound(players, match);

        Leave(players.Host, match);
        CompletedMatch result = server.Services.GetRequiredService<ICompletedMatchSource>().GetPendingResults(1)
            .Single();

        Assert.False(result.Players.Single().IsWinner);
    }

    [Fact]
    public async Task LeaveMatch_GuestWinsByRemaining_PersistsRetiredPlayersActualFloors()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        MatchObservation board = CloseFirstRound(players, match);
        Guid host = players.Host.Session.PlayerId;
        int built = board.RoundSummaries.Single().Players.Single(player => player.PlayerId == host).FloorsBuilt;

        Leave(players.Host, match);
        CompletedMatch result = server.Services.GetRequiredService<ICompletedMatchSource>().GetPendingResults(1)
            .Single();

        Assert.Equal(built, result.Players.Single().FloorsBuilt);
    }

    [Fact]
    public async Task LeaveMatch_AllObserversGone_ReleasesAfterStatisticsAcknowledgment()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        CloseFirstRound(players, match);
        Leave(players.All[1], match);
        Leave(players.Host, match);
        ICompletedMatchSource statistics = server.Services.GetRequiredService<ICompletedMatchSource>();
        var lifecycle = server.Services.GetRequiredService<IMatchLifecycle>();
        CompletedMatch result = statistics.GetPendingResults(1).Single();
        _ = lifecycle.ReadLifecycle(match.MatchId) ?? throw new InvalidOperationException("Missing pending record.");
        await RecordResultsAsync(server, result, failFirstWrite: false);

        statistics.AcknowledgeResult(match.MatchId);

        Assert.Null(lifecycle.ReadLifecycle(match.MatchId));
    }

    [Theory]
    [InlineData(-1, null)]
    [InlineData(0, ServiceErrorCodes.LobbyNotFound)]
    public async Task ReconnectMatch_DisconnectedObserverAtDeadline_MatchesAccess(long ticks, string? errorCode)
    {
        var clock = new ResultClock();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        FinishMatch(players, match);
        PlayerChannel guest = players.All[1];
        await DisconnectObserverAsync(players.Host, guest, match);
        using DuplexChannelFactory<ILobbyService> factory = server.CreateDuplexFactory<ILobbyService>(new Callbacks());
        ILobbyService channel = factory.CreateChannel();
        clock.Now = clock.Now.AddMinutes(5).AddTicks(ticks);

        Exception? failure = Record.Exception(() => channel.ReconnectMatch(new MatchPresenceRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = guest.Session.Token
        }));
        ((IClientChannel)channel).Abort();
        factory.Abort();
        string? actual = failure is null ? null : ((FaultException<ServiceFault>)failure).Detail.ErrorCode;

        Assert.Equal(errorCode, actual);
    }

    [Fact]
    public async Task ProcessMatchClocks_ConnectedObserverAndExpiredGuest_PreservesFinalBoard()
    {
        var clock = new ResultClock();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        MatchObservation finished = FinishMatch(players, match);
        await DisconnectObserverAsync(players.Host, players.All[1], match);
        clock.Now = clock.Now.AddMinutes(5);
        var lobby = server.Services.GetRequiredService<LobbyService>();

        lobby.ProcessExpiredMatchTurns();
        MatchObservation result = players.Host.Channel.ReadBoard(match.LobbyCode, players.Host.Session.Token);

        Assert.Equal(finished.Revision, result.Revision);
    }

    [Fact]
    public async Task ProcessMatchClocks_LastDisconnectedPlayerExpires_ProducesResultWithoutWinner()
    {
        var clock = new ResultClock();
        await using LobbyHarness server = await LobbyHarness.StartAsync(clock: clock);
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        CloseFirstRound(players, match);
        await DisconnectObserverAsync(players.Host, players.All[1], match);
        Leave(players.Host, match);
        LobbyService lobby = server.Services.GetRequiredService<LobbyService>();
        clock.Now = clock.Now.AddSeconds(45);
        lobby.ProcessExpiredMatchTurns();
        clock.Now = clock.Now.AddSeconds(45);

        lobby.ProcessExpiredMatchTurns();
        CompletedMatch completed = server.Services.GetRequiredService<ICompletedMatchSource>()
            .GetPendingResults(1).Single();

        Assert.Null(completed.SoleWinner);
    }

    [Fact]
    public async Task LeaveMatch_HostLeavesBeforeFirstRound_AccreditsParticipationWhenMatchLaterEnds()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 3, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        PlayerChannel observer = players.All[1];
        Leave(players.Host, match);
        CloseFirstRound(players, match, observer);

        Leave(players.All[2], match);
        CompletedMatch completed = server.Services.GetRequiredService<ICompletedMatchSource>()
            .GetPendingResults(1).Single();

        Assert.Equal(players.Host.Session.PlayerId, completed.Players.Single().PlayerId);
    }

    [Fact]
    public async Task ReconnectMatch_RecentTerminalResultAfterRestart_RestoresBoardVersion()
    {
        using SqliteConnection connection = new("Data Source=:memory:");
        await connection.OpenAsync();
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            var original = await CloseAndSaveMatchAsync(connection, directory.FullName);
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness restarted = await LobbyHarness.StartAsync(connection, journal);
            using DuplexChannelFactory<ILobbyService> factory =
                restarted.CreateDuplexFactory<ILobbyService>(new Callbacks());
            ILobbyService channel = factory.CreateChannel();

            channel.ReconnectMatch(new MatchPresenceRequest
            {
                LobbyCode = original.Match.LobbyCode, MatchId = original.Match.MatchId, SessionToken = original.Token
            });
            MatchObservation board = channel.ReadBoard(original.Match.LobbyCode, original.Token);
            ((IClientChannel)channel).Abort();
            factory.Abort();

            Assert.Equal(original.Revision, board.Revision);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static async Task<(MatchIdentity Match, string Token, long Revision)> CloseAndSaveMatchAsync(
        SqliteConnection connection, string path)
    {
        using RecoveryDirectory journal = new(path);
        await using LobbyHarness server = await LobbyHarness.StartAsync(connection, journal);
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        Leave(players.All[1], match);
        string token = players.Host.Session.Token;
        long revision = players.Host.Channel.ReadBoard(match.LobbyCode, token).Revision;
        return (match, token, revision);
    }

    private static async Task DisconnectObserverAsync(PlayerChannel observer, PlayerChannel target,
        MatchIdentity match)
    {
        ((IClientChannel)target.Channel).Abort();
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
        while (!observer.Channel.GetPreparation(match.LobbyCode, observer.Session.Token).DisconnectedPlayerIds
            .Contains(target.Session.PlayerId))
        {
            await Task.Delay(TimeSpan.FromMilliseconds(20), timeout.Token);
        }
    }

    private static void Leave(PlayerChannel player, MatchIdentity match)
    {
        player.Channel.LeaveMatch(new MatchLeaveRequest
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = player.Session.Token
        });
    }

    private static MatchObservation CloseFirstRound(PlayerChannels players, MatchIdentity match,
        PlayerChannel? observer = null)
    {
        PlayerChannel channel = observer ?? players.Host;
        MatchObservation board = channel.Channel.ReadBoard(match.LobbyCode, channel.Session.Token);
        for (int turn = 0; turn < TurnLimit && board.RoundSummaries.Count == 0; turn++)
        {
            board = PlayTurn(players.For(board.CurrentTurnPlayerId), match.LobbyCode, board);
        }

        return board;
    }

    private sealed class ResultClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;

        public override DateTimeOffset GetUtcNow()
        {
            return Now;
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_MatchesGetPendingResults()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            Guid second = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            Assert.Equal(new[] { second, first }, source.GetPendingResults(16).Select(result => result.MatchId));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_LeavesEmptyToListAsync()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);

            Assert.Empty(await database.MatchHistory.ToListAsync());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_LeavesEmptyAsNoTrackingToListAsync()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();

            Assert.Empty(await database.PlayerStats.AsNoTracking().ToListAsync());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_HasOneMessages()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            string warning = Assert.Single(server.Log.Messages(2301));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_WarningReportsOutcome()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            string warning = server.Log.Messages(2301).First();

            Assert.Contains("7200 seconds", warning, StringComparison.Ordinal);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_WarningReportsOutcome6()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            string warning = server.Log.Messages(2301).First();

            Assert.DoesNotContain("rejected result", warning, StringComparison.Ordinal);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_MatchesMatchId()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            Guid second = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            _ = server.Log.Messages(2301).First();

            worker.ProcessPending(CancellationToken.None);

            Assert.Equal(second, (await database.MatchHistory.SingleAsync()).MatchId);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_MatchesSingleMatchId()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            _ = server.Log.Messages(2301).First();

            worker.ProcessPending(CancellationToken.None);

            _ = (await database.MatchHistory.SingleAsync()).MatchId;

            Assert.Equal(first, source.GetPendingResults(16)[0].MatchId);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_HasOneGetPendingResults()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            _ = server.Log.Messages(2301).First();

            worker.ProcessPending(CancellationToken.None);

            _ = (await database.MatchHistory.SingleAsync()).MatchId;

            Assert.Single(source.GetPendingResults(16));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_MatchesCountAsync()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            _ = server.Log.Messages(2301).First();

            worker.ProcessPending(CancellationToken.None);

            _ = (await database.MatchHistory.SingleAsync()).MatchId;

            await database.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectOneResult");
            string blockedMarker = Path.Combine(directory.FullName, "matches-v1", first.ToString("N"),
                "statistics-recorded.json.pending");
            Directory.CreateDirectory(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            Assert.Equal(2, await database.MatchHistory.CountAsync());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_MatchesGetPendingResultsMatchId()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            _ = server.Log.Messages(2301).First();

            worker.ProcessPending(CancellationToken.None);

            _ = (await database.MatchHistory.SingleAsync()).MatchId;

            await database.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectOneResult");
            string blockedMarker = Path.Combine(directory.FullName, "matches-v1", first.ToString("N"),
                "statistics-recorded.json.pending");
            Directory.CreateDirectory(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            _ = await database.MatchHistory.CountAsync();

            Assert.Equal(first, source.GetPendingResults(16)[0].MatchId);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_HasOneSourceGetPendingResults()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            _ = server.Log.Messages(2301).First();

            worker.ProcessPending(CancellationToken.None);

            _ = (await database.MatchHistory.SingleAsync()).MatchId;

            await database.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectOneResult");
            string blockedMarker = Path.Combine(directory.FullName, "matches-v1", first.ToString("N"),
                "statistics-recorded.json.pending");
            Directory.CreateDirectory(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            _ = await database.MatchHistory.CountAsync();

            Assert.Single(source.GetPendingResults(16));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_LeavesEmptyGetPendingResults()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            _ = server.Log.Messages(2301).First();

            worker.ProcessPending(CancellationToken.None);

            _ = (await database.MatchHistory.SingleAsync()).MatchId;

            await database.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectOneResult");
            string blockedMarker = Path.Combine(directory.FullName, "matches-v1", first.ToString("N"),
                "statistics-recorded.json.pending");
            Directory.CreateDirectory(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            _ = await database.MatchHistory.CountAsync();

            Directory.Delete(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            Assert.Empty(source.GetPendingResults(16));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_MatchesMatchHistoryCountAsync()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            _ = server.Log.Messages(2301).First();

            worker.ProcessPending(CancellationToken.None);

            _ = (await database.MatchHistory.SingleAsync()).MatchId;

            await database.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectOneResult");
            string blockedMarker = Path.Combine(directory.FullName, "matches-v1", first.ToString("N"),
                "statistics-recorded.json.pending");
            Directory.CreateDirectory(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            _ = await database.MatchHistory.CountAsync();

            Directory.Delete(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16);

            Assert.Equal(2, await database.MatchHistory.CountAsync());
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_MatchesStatistics()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            _ = server.Log.Messages(2301).First();

            worker.ProcessPending(CancellationToken.None);

            _ = (await database.MatchHistory.SingleAsync()).MatchId;

            await database.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectOneResult");
            string blockedMarker = Path.Combine(directory.FullName, "matches-v1", first.ToString("N"),
                "statistics-recorded.json.pending");
            Directory.CreateDirectory(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            _ = await database.MatchHistory.CountAsync();

            Directory.Delete(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16);
            _ = await database.MatchHistory.CountAsync();
            var statistics = await database.PlayerStats.ToListAsync();

            Assert.Equal(2, statistics.Count);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task StatisticsWorker_RepeatedWriteFailure_ExcludesStatistics()
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(directory.FullName);
            await using LobbyHarness server = await LobbyHarness.StartAsync(recovery: journal);
            using PlayerChannels firstRoom = new(server, 2, CreateRegisteredSession(server));
            using PlayerChannels secondRoom = new(server, 2, CreateRegisteredSession(server));
            Guid first = FinishMatch(firstRoom, firstRoom.StartMatch()).MatchId;
            _ = FinishMatch(secondRoom, secondRoom.StartMatch()).MatchId;
            ICompletedMatchSource source = server.Services.GetRequiredService<ICompletedMatchSource>();
            CompletedMatch rejected = source.GetPendingResults(16).Single(result => result.MatchId == first);
            TimeProvider clock = new FixedClock(new DateTimeOffset(rejected.CompletedAt).AddHours(2));
            MatchStatisticsDiagnostics diagnostics = new(
                server.Services.GetRequiredService<ILogger<MatchStatisticsWorker>>(), clock);
            using MatchStatisticsWorker worker = new(source, server.Services.GetRequiredService<IServiceScopeFactory>(),
                diagnostics);
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            var connection = (SqliteConnection)database.Database.GetDbConnection();
            connection.CreateFunction("BlockedResult", (string id) => Guid.Parse(id) == first);
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectOneResult BEFORE INSERT ON MatchHistory "
                + "WHEN BlockedResult(NEW.MatchId) BEGIN SELECT RAISE(ABORT, 'rejected result'); END;");

            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16).Select(result => result.MatchId);
            _ = await database.MatchHistory.ToListAsync();
            _ = await database.PlayerStats.AsNoTracking().ToListAsync();
            _ = server.Log.Messages(2301).First();

            worker.ProcessPending(CancellationToken.None);

            _ = (await database.MatchHistory.SingleAsync()).MatchId;

            await database.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectOneResult");
            string blockedMarker = Path.Combine(directory.FullName, "matches-v1", first.ToString("N"),
                "statistics-recorded.json.pending");
            Directory.CreateDirectory(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            _ = await database.MatchHistory.CountAsync();

            Directory.Delete(blockedMarker);
            worker.ProcessPending(CancellationToken.None);

            _ = source.GetPendingResults(16);
            _ = await database.MatchHistory.CountAsync();
            var statistics = await database.PlayerStats.ToListAsync();

            Assert.DoesNotContain(statistics, stats => stats.MatchesPlayed != 1);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_RecordsOneCompletedMatch()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Single(trace.Original.Pending);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_OnlyRecordsRegisteredParticipant()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Single(trace.Original.Pending[0].Players);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_IdentifiesRegisteredParticipant()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(trace.Original.Host.PlayerId, trace.Original.Pending[0].Players[0].PlayerId);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_RecordsWinnerFromFinalBoard()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(trace.Original.Board.WinnerIds.Contains(trace.Original.Host.PlayerId),
            trace.Original.Pending[0].Players[0].IsWinner);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_RecordsFloorsFromAllRounds()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        int floors = trace.Original.Board.RoundSummaries.SelectMany(round => round.Players)
            .Where(player => player.PlayerId == trace.Original.Host.PlayerId).Sum(player => player.FloorsBuilt);

        Assert.Equal(floors, trace.Original.Pending[0].Players[0].FloorsBuilt);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_ReturnsDatabaseFailureOnInitialWrite()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.IsType<DbUpdateException>(trace.Original.Write.Failure);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_RollsBackMatchHistoryOnFailedWrite()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(0, trace.Original.Write.HistoryAfterFailure);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_RollsBackPlayerStatsOnFailedWrite()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(0, trace.Original.Write.StatsAfterFailure);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_DeterminesMatchIdentityOnSuccessfulRetry()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(trace.Original.Pending[0].MatchId, trace.Original.Write.MatchId);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_CountsMatchOnceOnSuccessfulRetry()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(1, trace.Original.Write.MatchesPlayed);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_ReplaysExactlyOneUnacknowledgedResult()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Single(trace.Replayed);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_ReplaysOriginalMatchIdentity()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(trace.Original.Pending[0].MatchId, trace.Replayed[0].MatchId);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_ReplaysOriginalParticipants()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(trace.Original.Pending[0].Players, trace.Replayed[0].Players);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_KeepsOriginalMatchRecordAfterReplay()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(trace.Original.Pending[0].MatchId, trace.ReplayedWrite.MatchId);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_PersistsFinalScoreWithBonuses()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();
        int expected = trace.Original.Board.Players.Max(player => player.GlobalFloors);

        Assert.Equal(expected, trace.ReplayedWrite.WinningHeight);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FinishedMatch_UnacknowledgedResult_DoesNotCountDuplicateMatchAfterReplay(bool damagedMarker)
    {
        ResultRecovery trace = await ReadResultRecoveryAsync(damagedMarker);

        Assert.Equal(1, trace.ReplayedWrite.MatchesPlayed);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_PublishesOneRankingEntryForGuest()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Single(trace.Ranking.Entries);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_RejectsGuestsPersonalRecordWithTypedFault()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.IsType<FaultException<ServiceFault>>(trace.Ranking.GuestFault);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_RejectsGuestsPersonalRecordAsUnauthorized()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(ServiceErrorCodes.Unauthorized,
            (trace.Ranking.GuestFault as FaultException<ServiceFault>)?.Detail.ErrorCode);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_PublishesFloorsOnRanking()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(trace.Replayed[0].Players[0].FloorsBuilt, trace.Ranking.Entries[0].FloorsBuilt);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_PublishesWinsOnRanking()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(trace.Replayed[0].Players[0].IsWinner ? 1 : 0, trace.Ranking.Entries[0].MatchesWon);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_CountsOneMatchInPersonalRecord()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(1, trace.Ranking.Personal.MatchesPlayed);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_SharesWinCountAcrossStatistics()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(trace.Ranking.Entries[0].MatchesWon, trace.Ranking.Personal.MatchesWon);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_PersistsHighestSkyscraper()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(trace.Replayed[0].Players[0].HighestSkyscraper, trace.Ranking.HighestSkyscraper);
    }

    [Fact]
    public async Task FinishedMatch_UnacknowledgedResult_ClearsPendingResultAfterAcknowledgment()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync();

        Assert.Equal(0, trace.AfterAcknowledgment);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task FinishedMatch_UnacknowledgedResult_KeepsAcknowledgmentAfterRestart(bool damagedMarker)
    {
        ResultRecovery trace = await ReadResultRecoveryAsync(damagedMarker);

        Assert.Equal(0, trace.AfterAcknowledgmentAndRestart);
    }

    [Fact]
    public async Task FinishedMatch_AcknowledgmentWriteFails_KeepsPendingResult()
    {
        ResultRecovery trace = await ReadResultRecoveryAsync(blockAcknowledgment: true);

        Assert.Equal(1, trace.AfterAcknowledgment);
    }

    private static async Task<ResultRecovery> ReadResultRecoveryAsync(bool damagedMarker = false,
        bool blockAcknowledgment = false)
    {
        DirectoryInfo directory = Directory.CreateTempSubdirectory();
        FixedClock clock = new(DateTimeOffset.UtcNow);
        await using SqliteConnection database = new("Data Source=:memory:");
        await database.OpenAsync();
        try
        {
            PreparedResult original = await FinishAndRecordAsync(database, directory.FullName, clock);
            if (damagedMarker)
            {
                string matchPath = Path.Combine(directory.FullName, "matches-v1",
                    original.Pending[0].MatchId.ToString("N"));
                string marker = Path.Combine(matchPath, "statistics-recorded.json");
                File.WriteAllText(marker, "tru");
            }
            CompletedMatch[] pending;
            ResultWrite replayedWrite;
            RankingRead ranking;
            int remaining;
            using (RecoveryDirectory journal = new(directory.FullName))
            await using (LobbyHarness restarted = await LobbyHarness.StartAsync(database, journal, clock))
            {
                ICompletedMatchSource source = restarted.Services.GetRequiredService<ICompletedMatchSource>();
                pending = source.GetPendingResults(16).ToArray();
                CompletedMatch replayed = pending.First();
                replayedWrite = await RecordResultsAsync(restarted, replayed, failFirstWrite: false);
                ranking = await ReadRankingAsync(restarted, original.Host.Token);
                if (blockAcknowledgment)
                {
                    AcknowledgeWithBlockedWrite(source, directory.FullName, replayed.MatchId);
                }
                else
                {
                    source.AcknowledgeResult(replayed.MatchId);
                }
                remaining = source.GetPendingResults(16).Count;
            }

            using RecoveryDirectory acknowledged = new(directory.FullName);
            await using LobbyHarness finalHost = await LobbyHarness.StartAsync(database, acknowledged, clock);
            int afterRestart = finalHost.Services.GetRequiredService<ICompletedMatchSource>()
                .GetPendingResults(16).Count;
            return new ResultRecovery
            {
                Original = original,
                Replayed = pending,
                ReplayedWrite = replayedWrite,
                Ranking = ranking,
                AfterAcknowledgment = remaining,
                AfterAcknowledgmentAndRestart = afterRestart
            };
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static void AcknowledgeWithBlockedWrite(ICompletedMatchSource source, string root, Guid id)
    {
        string path = Path.Combine(root, "matches-v1", id.ToString("N"), "statistics-recorded.json.pending");
        Directory.CreateDirectory(path);
        bool isWriteBlocked = false;
        try
        {
            source.AcknowledgeResult(id);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            isWriteBlocked = true;
        }

        if (!isWriteBlocked)
        {
            throw new InvalidOperationException("The acknowledgment fixture did not block the write.");
        }
    }

    private static async Task<PreparedResult> FinishAndRecordAsync(SqliteConnection database, string directory,
        TimeProvider clock)
    {
        using RecoveryDirectory journal = new(directory);
        await using LobbyHarness server = await LobbyHarness.StartAsync(database, journal, clock);
        using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
        MatchIdentity match = players.StartMatch();
        AuthenticatedSession host = players.Host.Session;
        MatchObservation board = FinishMatch(players, match);
        CompletedMatch[] pending = server.Services.GetRequiredService<ICompletedMatchSource>()
            .GetPendingResults(16).ToArray();
        ResultWrite write = await RecordResultsAsync(server, pending.First(), failFirstWrite: true);
        return new PreparedResult
        {
            Host = host,
            Board = board,
            Pending = pending,
            Write = write
        };
    }

    private static MatchObservation FinishMatch(PlayerChannels players, MatchIdentity match)
    {
        MatchObservation board = players.Host.Channel.ReadBoard(match.LobbyCode, players.Host.Session.Token);
        for (int turn = 0; turn < TurnLimit && board.EndReason == MatchEndReason.None; turn++)
        {
            board = PlayTurn(players.For(board.CurrentTurnPlayerId), match.LobbyCode, board);
        }

        if (board.EndReason != MatchEndReason.Completed)
        {
            throw new InvalidOperationException("The statistics fixture could not reach a completed match.");
        }

        return board;
    }

    private static AuthenticatedSession CreateRegisteredSession(LobbyHarness server)
    {
        DateTime expiration = DateTime.UtcNow.AddMinutes(5);
        string token = server.SeedRegisteredSession(expiration, false);
        using IServiceScope scope = server.Services.CreateScope();
        SessionIdentity identity = scope.ServiceProvider.GetRequiredService<ISessionIdentityResolver>().Require(token);
        return new AuthenticatedSession
        {
            Token = token, PlayerId = identity.PlayerId, Username = identity.Username, ExpiresAt = expiration
        };
    }

    private static async Task<ResultWrite> RecordResultsAsync(
        LobbyHarness server, CompletedMatch result, bool failFirstWrite)
    {
        using IServiceScope scope = server.Services.CreateScope();
        var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        var recorder = scope.ServiceProvider.GetRequiredService<CompletedMatchRecorder>();
        Exception? failure = null;
        int? historyAfterFailure = null;
        int? statsAfterFailure = null;
        if (failFirstWrite)
        {
            await database.Database.ExecuteSqlRawAsync(
                "CREATE TRIGGER RejectStatistics BEFORE INSERT ON PlayerStats "
                + "BEGIN SELECT RAISE(ABORT, 'statistics unavailable'); END;");
            failure = Record.Exception(() => recorder.Record(result, CancellationToken.None));
            database.ChangeTracker.Clear();
            historyAfterFailure = await database.MatchHistory.CountAsync();
            statsAfterFailure = await database.PlayerStats.CountAsync();
            await database.Database.ExecuteSqlRawAsync("DROP TRIGGER RejectStatistics");
        }

        recorder.Record(result, CancellationToken.None);
        var history = await database.MatchHistory.SingleAsync();
        return new ResultWrite
        {
            Failure = failure,
            HistoryAfterFailure = historyAfterFailure,
            StatsAfterFailure = statsAfterFailure,
            MatchId = history.MatchId,
            WinningHeight = history.WinningHeight,
            MatchesPlayed = (await database.PlayerStats.SingleAsync()).MatchesPlayed
        };
    }

    private static async Task<RankingRead> ReadRankingAsync(LobbyHarness server, string token)
    {
        using ChannelFactory<IStatisticsService> factory =
            server.CreateFactory<IStatisticsService>("/StatisticsService");
        IStatisticsService channel = factory.CreateChannel();
        try
        {
            string guest = server.Guests.Create().Token;
            RankingEntry[] entries = channel.GetRanking(guest).ToArray();
            PlayerMatchRecord record = channel.GetMyRecord(token);
            Exception? denied = Record.Exception(() => channel.GetMyRecord(guest));
            using IServiceScope scope = server.Services.CreateScope();
            var database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
            int highestSkyscraper = (await database.PlayerStats.SingleAsync()).HighestSkyscraper;
            return new RankingRead
            {
                Entries = entries,
                Personal = record,
                GuestFault = denied,
                HighestSkyscraper = highestSkyscraper
            };
        }
        finally
        {
            ((IClientChannel)channel).Abort();
            factory.Abort();
        }
    }

    private sealed record PreparedResult
    {
        public required AuthenticatedSession Host { get; init; }
        public required MatchObservation Board { get; init; }
        public required CompletedMatch[] Pending { get; init; }
        public required ResultWrite Write { get; init; }
    }

    private sealed record ResultRecovery
    {
        public required PreparedResult Original { get; init; }
        public required CompletedMatch[] Replayed { get; init; }
        public required ResultWrite ReplayedWrite { get; init; }
        public required RankingRead Ranking { get; init; }
        public required int AfterAcknowledgment { get; init; }
        public required int AfterAcknowledgmentAndRestart { get; init; }
    }

    private sealed record ResultWrite
    {
        public required Exception? Failure { get; init; }
        public required int? HistoryAfterFailure { get; init; }
        public required int? StatsAfterFailure { get; init; }
        public required Guid MatchId { get; init; }
        public required int WinningHeight { get; init; }
        public required int MatchesPlayed { get; init; }
    }

    private sealed record RankingRead
    {
        public required RankingEntry[] Entries { get; init; }
        public required PlayerMatchRecord Personal { get; init; }
        public required Exception? GuestFault { get; init; }
        public required int HighestSkyscraper { get; init; }
    }

    private void ReadUpdates(PlayerChannels players, MatchIdentity match,
        (Dictionary<Guid, MatchRead> Baselines, List<TransferObservation> Transfers) state)
    {
        var (baselines, transfers) = state;
        foreach (PlayerChannel player in players.All)
        {
            Guid playerId = player.Session.PlayerId;
            MatchRead baseline = baselines[playerId];
            TransferObservation observation = ReadPlayerUpdate(player, match, baseline);
            transfers.Add(observation);
            MatchRead merged = observation.States.Merged;
            TransferSizes sizes = observation.Sizes;
            baselines[playerId] = merged;
            if (player == players.Host)
            {
                _output.WriteLine(
                    $"{players.All.Count} jugadores, rondas cerradas: {merged.Board.RoundSummaries.Count}, "
                    + $"revisión {baseline.Board.Revision} → {merged.Board.Revision}: "
                    + $"completa {sizes.Full}, incremental {sizes.Delta}, sin cambios {sizes.Unchanged}"
                    + " bytes de XML binario (solicitud y respuesta).");
            }
        }
    }

    private static TransferObservation ReadPlayerUpdate(
        PlayerChannel player, MatchIdentity match, MatchRead baseline)
    {
        ILobbyService channel = player.Channel;
        Guid playerId = player.Session.PlayerId;
        MatchSyncRequest initial = Request(match, player.Session);
        MatchSyncRequest incremental = Request(match, player.Session);
        incremental.Known = MatchReads.Describe(baseline);

        MatchSyncUpdate full = channel.GetMatchUpdate(initial);
        MatchSyncUpdate delta = channel.GetMatchUpdate(incremental);
        MatchPrivateHand privateHand = channel.GetMatchPrivateHand(match.LobbyCode, player.Session.Token);
        MatchRead merged = MatchReads.Apply(delta, baseline, playerId);
        MatchRead expected = MatchReads.Apply(full, null, playerId);

        long deltaRequest = BinaryPayloadSize.Measure(incremental);
        long deltaPayload = BinaryPayloadSize.Measure(delta);
        incremental.Known = MatchReads.Describe(merged);
        MatchSyncUpdate unchanged = channel.GetMatchUpdate(incremental);
        MatchRead sameRevision = MatchReads.Apply(unchanged, merged, playerId);
        long fullRequest = BinaryPayloadSize.Measure(initial);
        long fullPayload = BinaryPayloadSize.Measure(full);
        long sameRevisionRequest = BinaryPayloadSize.Measure(incremental);
        long sameRevisionPayload = BinaryPayloadSize.Measure(unchanged);
        long largest = new[] { deltaRequest, deltaPayload, fullRequest, fullPayload, sameRevisionRequest,
            sameRevisionPayload }.Max();

        return new TransferObservation((playerId, baseline.Board.Revision, privateHand),
            (full, delta, unchanged), (expected, merged, sameRevision))
        {
            Sizes = new TransferSizes
            {
                Full = fullRequest + fullPayload,
                Delta = deltaRequest + deltaPayload,
                Unchanged = sameRevisionRequest + sameRevisionPayload,
                LargestMessage = largest
            }
        };
    }

    private sealed record TransferObservation(
        (Guid PlayerId, long Baseline, MatchPrivateHand PrivateHand) Reader,
        (MatchSyncUpdate Full, MatchSyncUpdate Delta, MatchSyncUpdate Unchanged) Replies,
        (MatchRead Expected, MatchRead Merged, MatchRead SameRevision) States)
    {
        public required TransferSizes Sizes { get; init; }
    }

    private static MatchSyncRequest Request(MatchIdentity match, AuthenticatedSession session)
    {
        return new MatchSyncRequest
        {
            LobbyCode = match.LobbyCode,
            MatchId = match.MatchId,
            SessionToken = session.Token
        };
    }

    [Fact]
    public async Task PlayTurn_WhenFirstReceiptIsDiscarded_RepeatedRequestDoesNotAdvanceAgain()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(server, 2);
        MatchIdentity match = players.StartMatch();
        MatchObservation before = players.Host.Channel.ReadBoard(match.LobbyCode, players.Host.Session.Token);
        PlayerChannel active = players.For(before.CurrentTurnPlayerId);
        MatchPrivateHand hand = active.Channel.GetMatchPrivateHand(match.LobbyCode, active.Session.Token);

        _ = SendTurn(active, match.LobbyCode, (before, hand));
        long accepted = players.Host.Channel.ReadBoard(match.LobbyCode, players.Host.Session.Token).Revision;
        if (accepted <= before.Revision)
        {
            throw new InvalidOperationException("The first action did not advance the board.");
        }

        _ = Record.Exception(() => SendTurn(active, match.LobbyCode, (before, hand)));
        long retried = players.Host.Channel.ReadBoard(match.LobbyCode, players.Host.Session.Token).Revision;

        Assert.Equal(accepted, retried);
    }

    [Fact]
    public async Task UseMatchMasterPlan_EarnedChain_CommitsTheWholeSequenceOverNetTcp()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();

        var (expected, applied) = PlayEarnedPlan(server);

        Assert.Equal(expected, applied);
    }

    private static (int[] Expected, int[] Applied) PlayEarnedPlan(LobbyHarness server)
    {
        for (int attempt = 0; attempt < 3; attempt++)
        {
            using PlayerChannels players = new(server, 2, CreateRegisteredSession(server));
            MatchIdentity match = players.StartMatch();
            if (TryPlayEarnedPlan(players, match) is { } confirmed)
            {
                return confirmed;
            }
        }

        throw new InvalidOperationException("No earned master plan could be played in the lab matches.");
    }

    private static (int[] Expected, int[] Applied)? TryPlayEarnedPlan(PlayerChannels players, MatchIdentity match)
    {
        string code = match.LobbyCode;
        MatchObservation board = players.Host.Channel.ReadBoard(code, players.Host.Session.Token);
        (int[] Expected, int[] Applied)? result = null;
        for (int turn = 0; turn < 300 && board.EndReason == MatchEndReason.None; turn++)
        {
            PlayerChannel active = players.For(board.CurrentTurnPlayerId);
            string token = active.Session.Token;
            MatchPrivateHand hand = active.Channel.GetMatchPrivateHand(code, token);
            var chain = FindPlan(board, hand);
            if (chain.Pile > 0)
            {
                result = RecordPlanOverNetTcp(active, (code, board.Revision), chain);
                break;
            }

            board = PlayTurn(active, code, board);
        }

        return result;
    }

    private static (int Pile, int First, int Second) FindPlan(MatchObservation board, MatchPrivateHand hand)
    {
        return hand.MasterPlans == 0 ? default : (from tower in board.Piles
            from first in hand.Cards
            from second in hand.Cards
            where tower.TopCardNumber is int top && MatchPlacementRules.IsValid(top, first)
                && MatchPlacementRules.IsValid(first, second)
            select (tower.Position, first, second)).FirstOrDefault();
    }

    private static (int[] Expected, int[] Applied) RecordPlanOverNetTcp(PlayerChannel player,
        (string Code, long Revision) read, (int Pile, int First, int Second) chain)
    {
        string code = read.Code;
        int[] expected = [chain.First, chain.Second];
        string token = player.Session.Token;
        MatchActionReceipt receipt = player.Channel.UseMatchMasterPlan(new MatchMasterPlanRequest
        {
            LobbyCode = code, SessionToken = token, PilePosition = chain.Pile,
            CardNumbers = [.. expected], ExpectedRevision = read.Revision
        });
        MatchBoardMove applied = player.Channel.ReadBoard(code, token).RecentMoves.Single(move =>
            move.Revision == receipt.Revision && move.ActionKind == MatchBoardActionKind.MasterPlan);
        return (expected, applied.CardNumbers.ToArray());
    }

    private static MatchObservation PlayTurn(PlayerChannel active, string lobbyCode, MatchObservation board)
    {
        return PlayTurnWithReceipt(active, lobbyCode, board).Board;
    }

    private static (MatchObservation Board, MatchActionReceipt Receipt) PlayTurnWithReceipt(
        PlayerChannel active, string lobbyCode, MatchObservation board)
    {
        string token = active.Session.Token;
        MatchPrivateHand hand = active.Channel.GetMatchPrivateHand(lobbyCode, token);
        MatchActionReceipt receipt = SendTurn(active, lobbyCode, (board, hand));
        MatchObservation updated = active.Channel.ReadBoard(lobbyCode, token);
        if (updated.MatchId != receipt.MatchId || updated.Revision != receipt.Revision
            || updated.Revision <= board.Revision)
        {
            throw new InvalidOperationException("The fixture could not advance the match using a valid receipt.");
        }

        return (updated, receipt);
    }

    private static MatchActionReceipt SendTurn(PlayerChannel active, string lobbyCode,
        (MatchObservation Board, MatchPrivateHand Hand) read)
    {
        (MatchObservation board, MatchPrivateHand hand) = read;
        string token = active.Session.Token;
        (int card, int pile) = (from tower in board.Piles
            from candidate in hand.Cards
            where tower.TopCardNumber is int top && MatchPlacementRules.IsValid(top, candidate)
            select (candidate, tower.Position)).FirstOrDefault();

        MatchActionReceipt receipt;
        if (pile == 0)
        {
            receipt = active.Channel.DismantleMatchTower(new MatchDismantleRequest
            {
                LobbyCode = lobbyCode,
                SessionToken = token,
                PilePosition = board.Piles.First(tower => tower.TopCardNumber.HasValue).Position,
                ExpectedRevision = board.Revision
            });
        }
        else
        {
            receipt = active.Channel.PlaceMatchCard(new MatchPlaceRequest
            {
                LobbyCode = lobbyCode,
                SessionToken = token,
                CardNumber = card,
                PilePosition = pile,
                ExpectedRevision = board.Revision
            });
        }

        return receipt;
    }

    private sealed class PlayerChannels : IDisposable
    {
        private readonly DuplexChannelFactory<ILobbyService> _factory;
        private readonly List<PlayerChannel> _players = new();

        public PlayerChannels(LobbyHarness server, int playerCount, AuthenticatedSession? host = null)
            : this(server, (playerCount, host, false), new Callbacks())
        {
        }

        public PlayerChannels(LobbyHarness server, int playerCount, ILobbyCallback callbacks)
            : this(server, (playerCount, null, false), callbacks)
        {
        }

        public PlayerChannels(LobbyHarness server, int playerCount, bool allRegistered)
            : this(server, (playerCount, null, allRegistered), new Callbacks())
        {
        }

        private PlayerChannels(LobbyHarness server,
            (int Count, AuthenticatedSession? Host, bool AllRegistered) roster, ILobbyCallback callbacks)
        {
            (int playerCount, AuthenticatedSession? host, bool allRegistered) = roster;
            _factory = server.CreateDuplexFactory<ILobbyService>(callbacks);
            for (int index = 0; index < playerCount; index++)
            {
                AuthenticatedSession session;
                if (index == 0)
                {
                    session = host ?? server.RegisterPlayer();
                }
                else
                {
                    session = allRegistered ? server.RegisterPlayer() : server.Guests.Create();
                }
                _players.Add(new PlayerChannel(session, _factory.CreateChannel()));
            }
        }

        public IReadOnlyList<PlayerChannel> All => _players;

        public PlayerChannel Host => _players[0];

        public PlayerChannel For(Guid playerId)
        {
            return _players.Single(player => player.Session.PlayerId == playerId);
        }

        public MatchIdentity StartMatch()
        {
            string lobby = Host.Channel.CreateLobby(true, _players.Count, Host.Session.Token);
            foreach (PlayerChannel player in _players.Skip(1))
            {
                player.Channel.JoinLobby(lobby, player.Session.Token);
            }

            foreach (PlayerChannel player in _players)
            {
                player.Channel.SetReady(lobby, true, player.Session.Token);
            }

            LobbyPreparation started = Host.Channel.StartMatch(lobby, Host.Session.Token);
            return new MatchIdentity(lobby, started.MatchId);
        }

        public void Dispose()
        {
            foreach (PlayerChannel player in _players)
            {
                ((IClientChannel)player.Channel).Abort();
            }

            _factory.Abort();
        }
    }

    private sealed record MatchIdentity(string LobbyCode, Guid MatchId);

    private sealed record TransferSizes
    {
        public required long Full { get; init; }
        public required long Delta { get; init; }
        public required long Unchanged { get; init; }
        public required long LargestMessage { get; init; }
    }

    private sealed record PlayerChannel(AuthenticatedSession Session, ILobbyService Channel);

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow()
        {
            return now;
        }
    }

    private sealed class Callbacks : ILobbyCallback
    {
        public void Notify(LobbyNotification notification)
        {
        }
    }
}

using System.Globalization;
using System.ServiceModel;
using System.Threading.Channels;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed partial class MatchSyncLongGameNetTcpTests
{
    [Fact]
    public async Task VoteToExpelMatchPlayer_WithTwoPlayers_ReturnsTooFewPlayersFault()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(host, 2);
        MatchIdentity match = players.StartMatch();
        PlayerChannel voter = players.Host;
        MatchRead before = voter.Channel.ReadMatch(match.LobbyCode, voter.Session.Token);
        MatchExpulsionVoteRequest request = new()
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = voter.Session.Token,
            TargetPlayerId = players.All[1].Session.PlayerId, ExpectedVotingRevision = before.Board.VotingRevision,
            Decision = MatchExpulsionDecision.Request
        };

        FaultException<ServiceFault>? fault = Record.Exception(() => voter.Channel.VoteToExpelMatchPlayer(request))
            as FaultException<ServiceFault>;

        Assert.Equal("MATCH_TOO_FEW_PLAYERS_TO_VOTE", fault?.Detail.ErrorCode);
    }

    [Fact]
    public async Task UseMatchInversion_UnavailableWildcard_RejectsWithoutChangingState()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(host, 2);
        MatchIdentity match = players.StartMatch();
        MatchObservation board = players.Host.Channel.ReadBoard(match.LobbyCode, players.Host.Session.Token);
        PlayerChannel active = players.For(board.CurrentTurnPlayerId);
        MatchPrivateHand hand = active.Channel.GetMatchPrivateHand(match.LobbyCode, active.Session.Token);
        var before = ReadTurnState(active, match.LobbyCode);
        MatchInversionRequest move = new()
        {
            LobbyCode = match.LobbyCode, MatchId = match.MatchId, SessionToken = active.Session.Token,
            CardNumber = hand.Cards[0], PilePosition = 1, ExpectedRevision = board.Revision
        };

        var fault = ReadCoverageFault(() => active.Channel.UseMatchInversion(move));

        Assert.Equal(((ServiceErrorCodes.MatchInversionUnavailable, ServiceMessageKeys.MatchInversionUnavailable),
            before), (fault, ReadTurnState(active, match.LobbyCode)));
    }

    [Fact]
    public async Task PlaceMatchCard_PreviousRevision_RejectsAndKeepsAuthoritativeState()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(host, 2);
        MatchIdentity match = players.StartMatch();
        var (active, request, _) = FindLegalCoveragePlacement(players, match);
        var before = ReadTurnState(active, match.LobbyCode);
        request.ExpectedRevision--;

        var fault = ReadCoverageFault(() => active.Channel.PlaceMatchCard(request));

        Assert.Equal(((ServiceErrorCodes.MatchStaleRevision, "Match.Error.Stale"), before),
            (fault, ReadTurnState(active, match.LobbyCode)));
    }

    [Fact]
    public async Task PlaceMatchCard_JournalWriteFails_KeepsDurableBoard()
    {
        var result = await ReadBlockedJournalPlacement();

        Assert.True(result.IsDurable);
    }

    [Fact]
    public async Task PlaceMatchCard_JournalWriteFails_LogsSanitizedStorageFailure()
    {
        var result = await ReadBlockedJournalPlacement();

        Assert.True(result.HasSafeDiagnostic);
    }

    [Fact]
    public async Task MatchAccess_RegisteredSessionRevoked_RejectsMoveAndPrivateHand()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        using PlayerChannels players = new(host, 2, allRegistered: true);
        MatchIdentity match = players.StartMatch();
        var (revoked, request, _) = FindLegalCoveragePlacement(players, match);
        PlayerChannel viewer = players.All.Single(player => player != revoked);
        var before = ReadTurnState(viewer, match.LobbyCode);
        AuthClient auth = new(new ServiceCaller(host.Transport));
        if (!auth.Logout(revoked.Session.Token).Value)
        {
            throw new InvalidOperationException("The fixture did not revoke the participant session.");
        }

        var move = ReadCoverageFault(() => revoked.Channel.PlaceMatchCard(request));
        var hand = ReadCoverageFault(() => revoked.Channel.GetMatchPrivateHand(match.LobbyCode, revoked.Session.Token));

        var denied = (ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized);
        Assert.Equal((denied, denied, before), (move, hand, ReadTurnState(viewer, match.LobbyCode)));
    }

    private static async Task<(bool IsDurable, bool HasSafeDiagnostic)> ReadBlockedJournalPlacement()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(storage.FullName);
            await using LobbyHarness host = await LobbyHarness.StartAsync(recovery: journal);
            CoverageCallbacks callbacks = new();
            using PlayerChannels players = new(host, 2, callbacks: callbacks);
            MatchIdentity match = players.StartMatch();
            var (active, request, nextCard) = FindLegalCoveragePlacement(players, match, needsAlternate: true);
            var before = ReadTurnState(active, match.LobbyCode);
            callbacks.ObserveAfter(before.Revision);
            string path = Path.Combine(storage.FullName, "matches-v1", match.MatchId.ToString("N"));
            int next = Directory.GetFiles(path, "*.event.json").Length + 1;
            DirectoryInfo obstruction = Directory.CreateDirectory(Path.Combine(path,
                next.ToString("D10", CultureInfo.InvariantCulture) + ".event.json.pending"));

            var fault = ReadCoverageFault(() => active.Channel.PlaceMatchCard(request));
            var after = ReadTurnState(active, match.LobbyCode);

            string[] logs = host.Log.Messages(2108).ToArray();
            bool sanitized = logs.Length == 1 && logs[0].Contains("PlaceMatchCard", StringComparison.Ordinal)
                && !logs[0].Contains(storage.FullName, StringComparison.Ordinal);
            bool durable = Directory.GetFiles(path, "*.event.json").Length == next - 1;
            obstruction.Delete();
            request.CardNumber = nextCard;
            MatchActionReceipt committed = active.Channel.PlaceMatchCard(request);
            using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(5));
            MatchBoardChanged published = await callbacks.Placements.Reader.ReadAsync(timeout.Token);
            return (fault == (ServiceErrorCodes.UnexpectedError, ServiceMessageKeys.Unexpected) && before == after
                && durable && published.CardNumber == nextCard && published.Revision == committed.Revision, sanitized);
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    private static (long Revision, Guid Turn, string Piles, string Hand) ReadTurnState(PlayerChannel active,
        string code)
    {
        string token = active.Session.Token;
        MatchObservation board = active.Channel.ReadBoard(code, token);
        MatchPrivateHand hand = active.Channel.GetMatchPrivateHand(code, token);
        return (board.Revision, board.CurrentTurnPlayerId,
            string.Join(';', board.Piles.Select(pile => $"{pile.Position}/{pile.TopCardNumber}/{pile.CardCount}")),
            string.Join(',', hand.Cards));
    }

    private static (PlayerChannel Active, MatchPlaceRequest Request, int NextCard) FindLegalCoveragePlacement(
        PlayerChannels players, MatchIdentity match, bool needsAlternate = false)
    {
        string code = match.LobbyCode;
        MatchObservation board = players.Host.Channel.ReadBoard(code, players.Host.Session.Token);
        for (int attempt = 0; attempt < 24; attempt++)
        {
            PlayerChannel active = players.For(board.CurrentTurnPlayerId);
            string token = active.Session.Token;
            MatchPrivateHand hand = active.Channel.GetMatchPrivateHand(code, token);
            foreach (MatchBoardPile pile in board.Piles)
            {
                int[] cards = hand.Cards.Where(candidate => MatchModuleRules.CanPlace(pile.TopCardNumber, candidate))
                    .Distinct().Take(2).ToArray();
                if (cards.Length < (needsAlternate ? 2 : 1))
                {
                    continue;
                }

                return (active, new MatchPlaceRequest
                {
                    LobbyCode = code, SessionToken = token, PilePosition = pile.Position, CardNumber = cards[0],
                    ExpectedRevision = board.Revision
                }, cards.Last());
            }

            board = PlayTurn(active, code, board);
        }

        throw new InvalidOperationException("The fixture did not reach a valid placement.");
    }

    private static (string? Code, string? Key) ReadCoverageFault(Action operation)
    {
        var fault = (Record.Exception(operation) as FaultException<ServiceFault>)?.Detail;
        return (fault?.ErrorCode, fault?.MessageKey);
    }
    private sealed class CoverageCallbacks : ILobbyCallback
    {
        private long _revision = long.MaxValue;

        public Channel<MatchBoardChanged> Placements { get; } = Channel.CreateUnbounded<MatchBoardChanged>();

        public void ObserveAfter(long revision)
        {
            Interlocked.Exchange(ref _revision, revision);
        }

        public void Notify(LobbyNotification notification)
        {
            if (notification.BoardChange is { ActionKind: MatchBoardActionKind.Placement } change
                && change.Revision > Interlocked.Read(ref _revision))
            {
                Placements.Writer.TryWrite(change);
            }
        }
    }

}

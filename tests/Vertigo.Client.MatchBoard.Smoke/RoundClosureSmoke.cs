using System.ServiceModel;
using System.Threading.Channels;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.MatchBoard.Smoke;

internal static class RoundClosureSmoke
{
    private const int MaximumRoundActions = 100;
    private const int MaximumPlacementDifference = 10;
    private static readonly TimeSpan NotificationTimeout = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan ExpectedTurnDuration = TimeSpan.FromSeconds(45);

    public static async Task<bool> VerifyAsync(
        (ILobbyClient Lobby, UserSession Session) first,
        (ILobbyClient Lobby, UserSession Session) second,
        string lobbyCode)
    {
        Channel<MatchBoardChanged> firstChanges = Channel.CreateUnbounded<MatchBoardChanged>();
        Channel<MatchBoardChanged> secondChanges = Channel.CreateUnbounded<MatchBoardChanged>();
        first.Lobby.MatchBoardUpdated += ObserveFirst;
        second.Lobby.MatchBoardUpdated += ObserveSecond;

        try
        {
            RoundParticipant firstPlayer = new(first.Lobby, first.Session, firstChanges.Reader);
            RoundParticipant secondPlayer = new(second.Lobby, second.Session, secondChanges.Reader);
            (MatchObservation board, bool dismantled) = await PlayFirstRoundAsync(firstPlayer, secondPlayer, lobbyCode);

            Check(board.RoundNumber == 2 && board.RoundSummaries.Count == 1, "The first round did not close.");
            Check(board.Piles is [{ Position: 1, CardCount: 1, TopCardNumber: not null }],
                "The second round must start with one foundation.");
            VerifySummary(board, first.Lobby.ReadBoard(lobbyCode, first.Session.Token));
            VerifySummary(board, second.Lobby.ReadBoard(lobbyCode, second.Session.Token));

            second.Lobby.Disconnect();
            second.Lobby.ReconnectMatch(new MatchPresenceRequest
            {
                MatchId = board.MatchId,
                LobbyCode = lobbyCode,
                SessionToken = second.Session.Token
            });
            VerifySummary(board, second.Lobby.ReadBoard(lobbyCode, second.Session.Token));

            if (dismantled)
            {
                await VerifyTurnExpiryAsync(firstPlayer, secondPlayer, (lobbyCode, board));
            }

            return dismantled;
        }
        finally
        {
            first.Lobby.MatchBoardUpdated -= ObserveFirst;
            second.Lobby.MatchBoardUpdated -= ObserveSecond;
        }

        void ObserveFirst(object? sender, MatchBoardChanged change)
        {
            firstChanges.Writer.TryWrite(change);
        }

        void ObserveSecond(object? sender, MatchBoardChanged change)
        {
            secondChanges.Writer.TryWrite(change);
        }
    }

    private static async Task<(MatchObservation Board, bool Dismantled)> PlayFirstRoundAsync(
        RoundParticipant first, RoundParticipant second, string lobbyCode)
    {
        MatchObservation board = first.Lobby.ReadBoard(lobbyCode, first.Session.Token);
        Check(board.RoundNumber == 1 && board.RoundSummaries.Count == 0, "Expected the first round in progress.");
        bool dismantled = false;
        for (int step = 0; step < MaximumRoundActions && board.RoundNumber == 1; step++)
        {
            RoundParticipant active =
                board.CurrentTurnPlayerId == first.Session.PlayerId ? first : second;
            TurnResult turn = PlayTurn((active.Lobby, active.Session), board, lobbyCode);
            if (!dismantled && turn.Kind == MatchBoardActionKind.Dismantle)
            {
                Check(turn.Board.Piles.Count == 2 && turn.Board.Piles.All(pile => pile.CardCount == 1),
                    "The first dismantle must replenish its tower and open a second one.");
                dismantled = true;
            }

            Check(turn.Board.Revision == board.Revision + 1, "A turn must increase the board revision once.");
            await VerifyTurnNoticesAsync((first.Changes, second.Changes), turn, active.Session.Username);
            board = turn.Board;
        }
        return (board, dismantled);
    }

    private static async Task VerifyTurnNoticesAsync(
        (ChannelReader<MatchBoardChanged> First, ChannelReader<MatchBoardChanged> Second) notices,
        TurnResult turn, string username)
    {
        using CancellationTokenSource timeout = new(NotificationTimeout);
        MatchBoardChanged firstChange = await notices.First.ReadAsync(timeout.Token);
        MatchBoardChanged secondChange = await notices.Second.ReadAsync(timeout.Token);
        CheckNotice(firstChange, turn, username);
        CheckNotice(secondChange, turn, username);
    }

    private static async Task VerifyTurnExpiryAsync(
        RoundParticipant first, RoundParticipant second, (string LobbyCode, MatchObservation Board) state)
    {
        string lobbyCode = state.LobbyCode;
        MatchObservation board = state.Board;
        await VerifyTurnDeadlineAsync((first, second), board, MatchBoardActionKind.TurnSkipped);
        MatchObservation skipped = first.Lobby.ReadBoard(lobbyCode, first.Session.Token);
        Check(skipped.ExpelledPlayerIds.Count == 0 && skipped.CurrentTurnPlayerId != board.CurrentTurnPlayerId
            && skipped.PresenceDeadlinesUtc.ContainsKey(board.CurrentTurnPlayerId),
            "The skipped player did not keep their seat during the grace period.");

        RoundParticipant active = skipped.CurrentTurnPlayerId == first.Session.PlayerId ? first : second;
        TurnResult response = PlayTurn((active.Lobby, active.Session), skipped, lobbyCode);
        await VerifyTurnNoticesAsync((first.Changes, second.Changes), response, active.Session.Username);
        MatchObservation retry = response.Board;
        VerifyRetryTurn(skipped, retry, board.CurrentTurnPlayerId);

        await VerifyTurnDeadlineAsync((first, second), retry, MatchBoardActionKind.TurnExpired);
        CheckAbandonment(first.Lobby.ReadBoard(lobbyCode, first.Session.Token), retry);
        CheckAbandonment(second.Lobby.ReadBoard(lobbyCode, second.Session.Token), retry);

        RoundParticipant expelled =
            board.CurrentTurnPlayerId == first.Session.PlayerId ? first : second;
        MatchPrivateHand hand = expelled.Lobby.GetMatchPrivateHand(lobbyCode, expelled.Session.Token);
        Check(hand.MatchId == board.MatchId && hand.PlayerId == expelled.Session.PlayerId
            && hand.Cards.Count == 0 && hand.MasterPlans == 0,
            "The expelled client could not refresh its board with an empty private hand.");
    }

    private static void VerifyRetryTurn(MatchObservation before, MatchObservation retry, Guid playerId)
    {
        Check(retry.CurrentTurnPlayerId == playerId && before.ServerTimeUtc is DateTimeOffset beforeMove
            && retry.ServerTimeUtc is DateTimeOffset afterMove && retry.TurnDeadlineUtc is DateTimeOffset deadline
            && deadline >= beforeMove + ExpectedTurnDuration && deadline <= afterMove + ExpectedTurnDuration,
            "The original player did not receive a full 45-second turn.");
    }

    private static async Task VerifyTurnDeadlineAsync((RoundParticipant First, RoundParticipant Second) players,
        MatchObservation board, MatchBoardActionKind expected)
    {
        DateTimeOffset deadline = board.TurnDeadlineUtc
            ?? throw new MatchSmokeCheckException("The server did not publish a turn deadline.");
        DateTimeOffset serverTime = board.ServerTimeUtc
            ?? throw new MatchSmokeCheckException("The server did not publish a clock sample.");
        TimeSpan remaining = deadline > serverTime ? deadline - serverTime : TimeSpan.Zero;
        using CancellationTokenSource timeout = new(remaining + NotificationTimeout);
        CheckTimeout(await players.First.Changes.ReadAsync(timeout.Token), board, expected);
        CheckTimeout(await players.Second.Changes.ReadAsync(timeout.Token), board, expected);
    }

    private static TurnResult PlayTurn(
        (ILobbyClient Lobby, UserSession Session) active, MatchObservation board, string lobbyCode)
    {
        MatchPrivateHand hand = active.Lobby.GetMatchPrivateHand(lobbyCode, active.Session.Token);
        (int Card, int Pile) placement = (from card in hand.Cards
                                         from pile in board.Piles
                                         where pile.TopCardNumber is int top
                                             && card - top is >= 1 and <= MaximumPlacementDifference
                                         select (card, pile.Position)).FirstOrDefault();
        int existingTower = board.Piles.First(pile => pile.TopCardNumber.HasValue).Position;
        MatchDismantleRequest request = new()
        {
            LobbyCode = lobbyCode,
            SessionToken = active.Session.Token,
            PilePosition = existingTower,
            ExpectedRevision = board.Revision
        };

        TurnResult result;
        (int First, int Second, int Pile) chain = FindMasterPlan(board, hand);
        if (chain.Pile != 0)
        {
            MatchActionReceipt receipt = active.Lobby.UseMatchMasterPlan(new MatchMasterPlanRequest
            {
                LobbyCode = lobbyCode,
                SessionToken = active.Session.Token,
                CardNumbers = new List<int> { chain.First, chain.Second },
                PilePosition = chain.Pile,
                ExpectedRevision = board.Revision
            });
            MatchObservation updated = ReadAcceptedBoard(active.Lobby, request, receipt);
            MatchBoardMove latest = updated.RecentMoves.Last();
            Check(latest.ActionKind == MatchBoardActionKind.MasterPlan && latest.Revision == updated.Revision
                && latest.PlayerId == active.Session.PlayerId && latest.PlayerUsername == active.Session.Username
                && latest.PilePosition == chain.Pile
                && latest.CardNumbers.SequenceEqual(new[] { chain.First, chain.Second }),
                "The master plan did not produce one history entry with the expected chain.");
            Console.WriteLine("PASS: MASTER PLAN CHAIN IN PUBLIC MOVE HISTORY");
            result = new TurnResult(updated, MatchBoardActionKind.MasterPlan, chain.Pile);
        }
        else
        {
            result = placement.Pile == 0 ? PlayDismantle(active.Lobby, request)
                : PlayPlacement(active.Lobby, request, placement);
        }

        return result;
    }

    private static (int First, int Second, int Pile) FindMasterPlan(MatchObservation board, MatchPrivateHand hand)
    {
        (int First, int Second, int Pile) chain = default;
        if (hand.MasterPlans > 0)
        {
            chain = (from pile in board.Piles
                     from first in hand.Cards
                     from second in hand.Cards
                     where pile.TopCardNumber is int top && first - top is >= 1 and <= MaximumPlacementDifference
                         && second - first is >= 1 and <= MaximumPlacementDifference
                     select (first, second, pile.Position)).FirstOrDefault();
        }

        return chain;
    }

    private static TurnResult PlayDismantle(ILobbyClient lobby, MatchDismantleRequest request)
    {
        MatchActionReceipt receipt = lobby.DismantleMatchTower(request);
        MatchObservation board = ReadAcceptedBoard(lobby, request, receipt);
        bool rejected = false;
        try
        {
            lobby.DismantleMatchTower(request);
        }
        catch (FaultException<ServiceFault> ex)
        {
            rejected = ex.Detail.MessageKey == "Match.Error.Stale";
        }

        Check(rejected, "Repeating the dismantle request did not return the stale revision fault.");

        return new TurnResult(board, MatchBoardActionKind.Dismantle, request.PilePosition);
    }

    private static TurnResult PlayPlacement(
        ILobbyClient lobby, MatchDismantleRequest request, (int Card, int Pile) placement)
    {
        bool rejected = false;
        try
        {
            lobby.DismantleMatchTower(request);
        }
        catch (FaultException<ServiceFault> ex)
        {
            rejected = ex.Detail.MessageKey == "Match.Error.PlacementAvailable";
        }

        Check(rejected, "The server accepted dismantling when a placement was available.");
        MatchActionReceipt receipt = lobby.PlaceMatchCard(new MatchPlaceRequest
        {
            LobbyCode = request.LobbyCode,
            SessionToken = request.SessionToken,
            CardNumber = placement.Card,
            PilePosition = placement.Pile,
            ExpectedRevision = request.ExpectedRevision
        });

        MatchObservation board = ReadAcceptedBoard(lobby, request, receipt);
        return new TurnResult(board, MatchBoardActionKind.Placement, placement.Pile);
    }

    private static MatchObservation ReadAcceptedBoard(
        ILobbyClient lobby, MatchDismantleRequest access, MatchActionReceipt receipt)
    {
        MatchObservation board = lobby.ReadBoard(access.LobbyCode, access.SessionToken);
        Check(board.MatchId == receipt.MatchId && board.Revision == receipt.Revision,
            "The match receipt did not identify the resulting board.");
        return board;
    }

    private static void CheckNotice(MatchBoardChanged notice, TurnResult turn, string username)
    {
        Check(notice.MatchId == turn.Board.MatchId && notice.Revision == turn.Board.Revision
            && notice.ActionKind == turn.Kind && notice.PilePosition == turn.Pile && notice.PlayerUsername == username,
            "A client received the wrong action notification.");
    }

    private static void CheckTimeout(MatchBoardChanged notice, MatchObservation before, MatchBoardActionKind kind)
    {
        Check(notice.MatchId == before.MatchId && notice.Revision == before.Revision + 1
            && notice.ActionKind == kind,
            "A client did not receive the turn-expiry notification.");
    }

    private static void CheckAbandonment(MatchObservation after, MatchObservation before)
    {
        Guid expelled = before.CurrentTurnPlayerId;
        Guid remaining = before.Players.Single(player => player.PlayerId != expelled).PlayerId;
        bool hadCompletedRound = before.RoundSummaries.Count > 0;
        Check(after.EndReason == MatchEndReason.Abandonment && after.CurrentTurnPlayerId == Guid.Empty
            && after.TurnDeadlineUtc is null && after.Revision == before.Revision + 1
            && after.WinnerIds.SequenceEqual(hadCompletedRound ? new[] { remaining } : Array.Empty<Guid>())
            && after.Players.Single(player =>
                player.PlayerId == remaining).FinalPosition == (hadCompletedRound ? 1 : null)
            && after.ExpelledPlayerIds.SequenceEqual(new[] { expelled }),
            "The timed-out match did not end with the expected outcome and expelled player.");
    }

    private static void VerifySummary(MatchObservation expected, MatchObservation received)
    {
        Check(received.RoundNumber == expected.RoundNumber && received.Revision == expected.Revision
            && received.CurrentTurnPlayerId == expected.CurrentTurnPlayerId,
            "The clients disagree on the opening player or board revision.");
        MatchRoundSummary actual = received.RoundSummaries.Single();
        MatchRoundSummary target = expected.RoundSummaries.Single();
        Check(actual.RoundNumber == 1 && actual.ClosedByPlayerId == target.ClosedByPlayerId
            && actual.Players.Count == 2 && actual.Players.OrderBy(score => score.PlayerId).Select(Score)
                .SequenceEqual(target.Players.OrderBy(score => score.PlayerId).Select(Score)),
            "The clients received different round summaries.");
        foreach (MatchRoundPlayerScore score in actual.Players)
        {
            MatchBoardPlayer player = received.Players.Single(player => player.PlayerId == score.PlayerId);
            Check(score.TotalFloors == score.FloorsBuilt + score.BonusFloors
                && player.GlobalFloors == score.TotalFloors && !string.IsNullOrWhiteSpace(score.PlayerUsername)
                && player.Username == score.PlayerUsername,
                "The round summary does not match the player name and total on the board.");
        }
    }

    private static (Guid PlayerId, int FloorsBuilt, int BonusFloors, int TotalFloors) Score(MatchRoundPlayerScore score)
    {
        return (score.PlayerId, score.FloorsBuilt, score.BonusFloors, score.TotalFloors);
    }

    private static void Check(bool condition, string message)
    {
        if (!condition)
        {
            throw new MatchSmokeCheckException(message);
        }
    }

    private sealed record RoundParticipant(
        ILobbyClient Lobby, UserSession Session, ChannelReader<MatchBoardChanged> Changes);

    private sealed record TurnResult(MatchObservation Board, MatchBoardActionKind Kind, int Pile);
}

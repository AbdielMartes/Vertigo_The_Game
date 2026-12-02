using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;

namespace Vertigo.Server.Game.Matches.Models;

internal sealed partial class MatchRecord
{
    private readonly Dictionary<Guid, int> _remainingRecycles = new();
    private readonly HashSet<Guid> _inversions = new();
    private bool _specialActions;
    private bool _upgradeSpecialActions;

    public bool ScheduleSpecialActions()
    {
        _upgradeSpecialActions = !_specialActions;
        return _upgradeSpecialActions;
    }

    private void ResetSpecialActions()
    {
        _remainingRecycles.Clear();
        _inversions.Clear();
        if (_specialActions)
        {
            foreach (Guid player in _activePlayerIds)
            {
                _remainingRecycles.Add(player, MatchBoardLimits.RecyclesPerRound);
            }

            if (_scoring.HasCompletedRounds)
            {
                _inversions.UnionWith(_scoring.GetLatestRoundLeaders().Where(_activePlayerIds.Contains));
            }
        }
    }

    public MatchPlacementResult TryRecycle(Guid playerId, MatchRecycle move, DateTimeOffset now)
    {
        MatchPlacementResult result = GetTurnRejection(playerId, move.ExpectedRevision, now)
            ?? GetRecycleRejection(playerId, move.CardNumber) ?? MatchPlacementResult.Applied;
        if (result == MatchPlacementResult.Applied)
        {
            int replacement = _deck.Exchange(move.CardNumber);
            _hands[playerId] = _hands[playerId].Select(card => card == move.CardNumber ? replacement : card).ToArray();
            _remainingRecycles[playerId]--;
            _pileRevision++;
            AdvanceActiveHands();
            RecordMove(playerId, (MatchBoardActionKind.Recycled, 0, null), Array.Empty<int>());
            CompleteTurn(playerId, now);
        }

        return result;
    }

    private MatchPlacementResult? GetRecycleRejection(Guid playerId, int card)
    {
        MatchPlacementResult? rejection = null;
        if (!_specialActions)
        {
            rejection = MatchPlacementResult.SpecialActionUnavailable;
        }
        else if (card == MatchBoardLimits.OpeningModule || !_hands[playerId].Contains(card))
        {
            rejection = MatchPlacementResult.CardNotOwned;
        }
        else if (_remainingRecycles[playerId] == 0)
        {
            rejection = MatchPlacementResult.RecycleLimitReached;
        }
        else if (_deck.RemainingCount == 0)
        {
            rejection = MatchPlacementResult.RecycleDeckEmpty;
        }
        else if (CanPlaceModule(card))
        {
            rejection = MatchPlacementResult.RecycleModuleNotBlocked;
        }

        return rejection;
    }

    public MatchPlacementResult TryInvert(Guid playerId, MatchInversion move, DateTimeOffset now)
    {
        MatchPlacementResult result = GetTurnRejection(playerId, move.ExpectedRevision, now)
            ?? GetInversionRejection(playerId, move) ?? MatchPlacementResult.Applied;
        if (result == MatchPlacementResult.Applied)
        {
            _inversions.Remove(playerId);
            ApplyModules(
                playerId,
                _piles[move.PilePosition - 1],
                ([move.CardNumber], MatchBoardActionKind.StructuralInversion));
            CompleteTurn(playerId, now);
        }

        return result;
    }

    private MatchPlacementResult? GetInversionRejection(Guid playerId, MatchInversion move)
    {
        MatchPlacementResult? rejection = null;
        if (!_specialActions)
        {
            rejection = MatchPlacementResult.SpecialActionUnavailable;
        }
        else if (!_inversions.Contains(playerId))
        {
            rejection = MatchPlacementResult.InversionUnavailable;
        }
        else if (!_hands[playerId].Contains(move.CardNumber))
        {
            rejection = MatchPlacementResult.CardNotOwned;
        }
        else if (move.PilePosition < 1 || move.PilePosition > _piles.Count)
        {
            rejection = MatchPlacementResult.InvalidPile;
        }
        else if (!MatchModuleRules.IsValidInversion(_piles[move.PilePosition - 1].TopCardNumber, move.CardNumber))
        {
            rejection = MatchPlacementResult.InvalidInversion;
        }

        return rejection;
    }

    private bool CanPlaceModule(int card)
    {
        return _piles.Any(pile => pile.TopCardNumber is int top && MatchPlacementRules.IsValid(top, card));
    }

    private MatchAvailableActions ReadAvailableActions(Guid player)
    {
        MatchAvailableActions actions = MatchAvailableActions.None;
        if (!IsTerminal)
        {
            IReadOnlyList<int> hand = _hands[player];
            bool normal = CanPlaceAnyModule(player);
            actions = normal ? MatchAvailableActions.Placement : ReadDismantleAvailability();
            if (normal && _masterPlans[player] > 0 && HasMasterPlanChain(hand))
            {
                actions |= MatchAvailableActions.MasterPlan;
            }

            if (_inversions.Contains(player) && HasInversionPlacement(hand))
            {
                actions |= MatchAvailableActions.Inversion;
            }

            if (HasRecycleCandidate(player))
            {
                actions |= MatchAvailableActions.Recycle;
            }
        }

        return actions;
    }

    private MatchAvailableActions ReadDismantleAvailability()
    {
        return _piles.Any(pile => pile.TopCardNumber.HasValue)
            ? MatchAvailableActions.Dismantle : MatchAvailableActions.None;
    }

    private bool HasRecycleCandidate(Guid player)
    {
        return _deck.RemainingCount > 0 && _remainingRecycles[player] > 0
            && _hands[player].Any(card => card != MatchBoardLimits.OpeningModule && !CanPlaceModule(card));
    }

    private bool HasInversionPlacement(IReadOnlyList<int> hand)
    {
        return _piles.Any(pile => hand.Any(card => MatchModuleRules.IsValidInversion(pile.TopCardNumber, card)));
    }

    private bool HasMasterPlanChain(IReadOnlyList<int> hand)
    {
        return hand.Any(first => CanPlaceModule(first) && hand.Any(second => MatchPlacementRules.IsValid(
            first,
            second)));
    }

    private bool HasAvailableTurn(Guid player)
    {
        // An occupied tower permits either placement or dismantling under the same turn rules.
        return ReadDismantleAvailability() != MatchAvailableActions.None || HasRecycleCandidate(player);
    }

    private void BeginEligibleTurn(Guid player, DateTimeOffset now)
    {
        if (_specialActions)
        {
            AdvanceToAvailableTurn(player, now, preserveDeadline: false);
        }
        else
        {
            BeginTurn(player, now);
        }
    }

    private void AdvanceToAvailableTurn(Guid player, DateTimeOffset now, bool preserveDeadline)
    {
        if (!HasAvailableTurn(player))
        {
            AdvancePastBlockedPlayers(player, now);
        }
        else if (!preserveDeadline)
        {
            BeginTurn(player, now);
        }
    }

    private void AdvancePastBlockedPlayers(Guid player, DateTimeOffset now)
    {
        Guid next = GetActivePlayersAfter(player).FirstOrDefault(HasAvailableTurn);
        if (next == Guid.Empty)
        {
            CloseRound(null, now);
        }
        else
        {
            RecordBlockedTurn(player);
            foreach (Guid skipped in GetActivePlayersAfter(player).TakeWhile(candidate => candidate != next))
            {
                RecordBlockedTurn(skipped);
            }

            BeginTurn(next, now);
        }
    }

    private void RecordBlockedTurn(Guid player)
    {
        RecordMove(player, (MatchBoardActionKind.TurnSkippedNoMoves, 0, null), Array.Empty<int>());
        AdvanceGameplayRevision();
    }

    private void AdvanceActionHandRevisions(Guid player)
    {
        if (_specialActions)
        {
            AdvanceActiveHands();
        }
        else
        {
            _handRevisions[player]++;
        }
    }

    private void DiscardRoundRewards()
    {
        _inversions.Clear();
        AdvanceActiveHands();
    }
}

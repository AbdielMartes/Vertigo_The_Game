using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.UI.Utilities.Validation;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class MatchViewModel
{
    private const int VisibleMoveLimit = 4;

    private SpecialAction _specialAction;
    private bool _isPreparingMasterPlan;
    private long? _planSession;

    public IRelayCommand SelectRecycleCommand { get; }
    public IRelayCommand SelectInversionCommand { get; }
    public IRelayCommand CancelMatchInteractionCommand { get; }
    public IRelayCommand ClearModuleSelectionCommand { get; }
    public IAsyncRelayCommand ConfirmSpecialActionCommand { get; }

    public bool IsRecycling => _specialAction == SpecialAction.Recycle;
    public bool IsInverting => _specialAction == SpecialAction.Inversion;
    public bool IsPreparingMasterPlan => _isPreparingMasterPlan;
    public bool IsSpecialActionSelected => _specialAction != SpecialAction.None;
    public bool AreSpecialResourcesVisible => RecyclesRemaining.HasValue;
    public string RecycleText => _text.Get("Match.Action.Recycle");
    public string InversionText => _text.Get("Match.Action.Inversion");
    public string ClearSelectionText => _text.Get("Match.Action.Clear");
    public string ConfirmSpecialActionText
    {
        get
        {
            string key = IsInverting ? "Match.Action.ConfirmInversion" : "Match.Action.ConfirmRecycle";
            return _text.Get(key);
        }
    }
    public string RecycleResourceText => string.Format(_text.Get("Match.Recycle.Remaining"), RecyclesRemaining ?? 0);
    public string InversionResourceText
    {
        get
        {
            string key = "Match.Action.InversionNotEarned";
            if (IsInversionAvailable)
            {
                key = "Match.Action.InversionReady";
            }
            else if (Results.HasLocalInversionAward)
            {
                key = "Match.Action.InversionSpent";
            }

            return _text.Get(key);
        }
    }
    public string DeckResourceText => _remainingDeckModules switch
    {
        0 => _text.Get("Match.DeckEmpty"),
        int count => string.Format(_text.Get("Match.Action.DeckCount"), count),
        _ => string.Empty
    };
    public bool IsDeckResourceVisible => _remainingDeckModules.HasValue;
    public string ActionStatusText => ReadActionStatusKey() is { Length: > 0 } key ? _text.Get(key) : string.Empty;

    private bool CanDismantlePile => !IsSpecialActionSelected && !IsPreparingMasterPlan && !_hasLegalPlacement;

    private bool CanInspectRecycle()
    {
        return CanInspectSpecialAction() && !IsRecycling;
    }

    private bool CanInspectInversion()
    {
        return CanInspectSpecialAction() && IsInversionAvailable && !IsInverting;
    }

    private bool CanInspectSpecialAction()
    {
        return AreSpecialResourcesVisible && CanSubmitTurn() && !IsPreparingMasterPlan && !HasMasterPlanDraft
            && SelectedCard is { CardNumber: not null } card && Hand.Contains(card);
    }

    private void SelectSpecialAction(SpecialAction action)
    {
        if (action == SpecialAction.Inversion ? CanInspectInversion() : CanInspectRecycle())
        {
            _specialAction = action;
            SelectedPile = null;
            RefreshTurnCommands();
        }
    }

    private bool CanConfirmSpecialAction()
    {
        return _specialAction switch
        {
            SpecialAction.Recycle => CanRecycleSelectedModule(),
            SpecialAction.Inversion => CanInvertSelectedTower(),
            _ => false
        };
    }

    private async Task ConfirmSpecialActionAsync()
    {
        if (CanConfirmSpecialAction())
        {
            Task submission = IsRecycling ? RecycleModuleAsync() : UseInversionAsync();
            ResetSpecialSelection();
            RefreshTurnCommands();
            await submission;
        }
    }

    private bool CanClearModuleSelection()
    {
        return !_isSubmittingTurn && !IsExitConfirmationOpen
            && (SelectedCard is not null || SelectedPile is not null
                || IsSpecialActionSelected || IsPreparingMasterPlan);
    }

    private void CancelMatchInteraction()
    {
        if (IsExitConfirmationOpen)
        {
            if (CancelExitCommand.CanExecute(null))
            {
                CancelExitCommand.Execute(null);
            }
        }
        else
        {
            ClearModuleSelection();
        }
    }

    private void ClearModuleSelection()
    {
        if (CanClearModuleSelection())
        {
            ResetSpecialSelection();
            CancelMasterPlan();
            SelectedCard = null;
            SelectedPile = null;
            RefreshTurnCommands();
        }
    }

    private void ResetSpecialSelection()
    {
        _specialAction = SpecialAction.None;
    }

    private bool CanSelectMasterPlan()
    {
        return CanSubmitTurn() && HasMasterPlans && !IsPreparingMasterPlan && (_session?.IsAuthenticated ?? true);
    }

    private void SelectMasterPlan()
    {
        ResetSpecialSelection();
        SelectedCard = null;
        SelectedPile = null;
        _planSession = _session?.Generation;
        SetProperty(ref _isPreparingMasterPlan, true, nameof(IsPreparingMasterPlan));
        RefreshTurnCommands();
    }

    private void CancelMasterPlan()
    {
        if (SetProperty(ref _isPreparingMasterPlan, false, nameof(IsPreparingMasterPlan)))
        {
            _planSession = null;
            ClearMasterPlanDraft();
            RefreshTurnCommands();
        }
    }

    private bool HasCurrentPlanSession()
    {
        return _session is null || (_planSession.HasValue && _session.Generation == _planSession);
    }

    private void UpdatePilePlanPreview()
    {
        int[] modules = MasterPlanSteps.Where(step => !step.IsTowerTop).Select(step => step.Number).ToArray();
        foreach (MatchPileRow pile in Piles)
        {
            pile.PlanModules = pile == SelectedPile ? modules : [];
        }
    }

    private void RefreshSpecialActionPresentation()
    {
        OnPropertyChanged(nameof(IsRecycling));
        OnPropertyChanged(nameof(IsInverting));
        OnPropertyChanged(nameof(IsSpecialActionSelected));
        OnPropertyChanged(nameof(ConfirmSpecialActionText));
        OnPropertyChanged(nameof(AreSpecialResourcesVisible));
        OnPropertyChanged(nameof(RecycleResourceText));
        OnPropertyChanged(nameof(InversionResourceText));
        OnPropertyChanged(nameof(DeckResourceText));
        OnPropertyChanged(nameof(IsDeckResourceVisible));
        OnPropertyChanged(nameof(BoardHintText));
        OnPropertyChanged(nameof(ActionStatusText));
        RefreshPileCompatibility();
        SelectRecycleCommand.NotifyCanExecuteChanged();
        SelectInversionCommand.NotifyCanExecuteChanged();
        ClearModuleSelectionCommand.NotifyCanExecuteChanged();
        ConfirmSpecialActionCommand.NotifyCanExecuteChanged();
    }

    private void RefreshPileCompatibility()
    {
        bool canAct = CanSubmitTurn() && !IsRecycling;
        bool assess = canAct && SelectedCard?.CardNumber is not null;
        bool canPlan = assess && HasMasterPlans && !IsSpecialActionSelected;
        bool canDismantle = canAct && CanDismantlePile;
        foreach (MatchPileRow pile in Piles)
        {
            pile.IsCompatible = assess && IsDirectPlacementCompatible(pile);
            pile.IsPlanCompatible = canPlan && CanAppendToPlanAt(pile);
            pile.CanDismantle = canDismantle && !pile.IsEmpty;
            pile.CompatibilityText = DescribePile(pile, assess);
        }
    }

    private bool IsDirectPlacementCompatible(MatchPileRow pile)
    {
        return !IsPreparingMasterPlan && !HasMasterPlanDraft && IsSelectedModuleCompatible(pile);
    }

    private bool CanAppendToPlanAt(MatchPileRow pile)
    {
        return (!HasMasterPlanDraft || ReferenceEquals(SelectedPile, pile))
            && _masterPlanDraft.CanAppend(pile.TopCardNumber, SelectedCard?.CardNumber);
    }

    private string DescribePile(MatchPileRow pile, bool assess)
    {
        string key = string.Empty;
        if (pile.IsCompatible)
        {
            key = IsInverting ? "Match.Action.InversionTarget" : "Match.Action.Compatible";
        }
        else if (pile.IsPlanCompatible)
        {
            key = "Match.Action.PlanTarget";
        }
        else if (pile.CanDismantle)
        {
            key = "Match.Action.DismantleTarget";
        }
        else if (assess)
        {
            key = "Match.Action.Incompatible";
        }

        return key.Length == 0 ? string.Empty : _text.Get(key);
    }

    private bool IsSelectedModuleCompatible(MatchPileRow pile)
    {
        return IsInverting && SelectedCard?.CardNumber is int module
            ? MatchModuleRules.IsValidInversion(pile.TopCardNumber, module)
            : MatchTurnRules.CanPlace(pile.TopCardNumber, SelectedCard?.CardNumber);
    }

    private string ReadActionStatusKey()
    {
        string key = string.Empty;
        if (_isSubmittingTurn)
        {
            key = "Match.Action.Pending";
        }
        else if (!IsReconnectRequired && !_isInfrastructureSuspended && !IsMatchUnavailable && !Results.HasFinalResult)
        {
            if (IsLastLocalMoveBlocked())
            {
                key = "Match.Action.Skipped";
            }
            else if (_isMyTurn && _hasCurrentHand)
            {
                key = ReadLocalTurnStatusKey();
            }
        }

        return key;
    }

    private bool IsLastLocalMoveBlocked()
    {
        return _session?.PlayerId is { } player && !_isMyTurn
            && _recentMoves.LastOrDefault(move =>
                move.PlayerId == player)?.ActionKind == MatchBoardActionKind.TurnSkippedNoMoves;
    }

    private string ReadLocalTurnStatusKey()
    {
        string key = string.Empty;
        if (IsRecycling)
        {
            key = ReadRecycleStatusKey();
        }
        else if (IsInverting)
        {
            bool hasTarget = Piles.Any(IsSelectedModuleCompatible);
            key = hasTarget ? "Match.Action.InversionHint" : "Match.Action.InversionNoTower";
        }
        else if (AvailableActions == MatchAvailableActions.None)
        {
            key = "Match.Action.NoMoves";
        }
        else if (IsModulePlacementHintVisible)
        {
            key = ReadBlockedModuleHint();
        }
        else if (IsCentralDeckEmpty)
        {
            key = "Match.Action.EmptyDeckNoRecycle";
        }

        return key;
    }

    private string ReadBlockedModuleHint()
    {
        return AvailableActions?.HasFlag(MatchAvailableActions.Recycle) == true
            || AvailableActions?.HasFlag(MatchAvailableActions.Inversion) == true
            || AvailableActions?.HasFlag(MatchAvailableActions.Dismantle) == true
            ? "Match.Action.BlockedOptions" : "Match.Action.BlockedModule";
    }

    private string ReadRecycleStatusKey()
    {
        string key = "Match.Action.RecycleHint";
        if (IsCentralDeckEmpty)
        {
            key = "Match.Error.RecycleDeckEmpty";
        }
        else if (RecyclesRemaining == 0)
        {
            key = "Match.Error.RecycleLimitReached";
        }
        else if (!IsModulePlacementHintVisible)
        {
            key = "Match.Error.RecycleModuleNotBlocked";
        }

        return key;
    }

    private void AddGlobalClosures(List<MatchMoveRow> rows)
    {
        long oldest = rows.Count == 0 ? 1 : rows.Min(move => move.Revision);
        foreach (MatchRoundSummary round in RoundSummaries)
        {
            if (round.IsClosedWithoutMoves && round.GlobalClosureRevision is long revision && revision >= oldest)
            {
                rows.Add(new MatchMoveRow(string.Format(_text.Get("Match.Move.GlobalClosure"), round.RoundNumber),
                    revision));
            }
        }
    }

    private enum SpecialAction
    {
        None,
        Recycle,
        Inversion
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Vertigo.Client.UI.Resources;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class MatchResultsViewModel : ViewModelBase
{
    private static readonly TimeSpan RoundPreviewDuration = TimeSpan.FromSeconds(4);
    private static readonly TimeSpan RoundStartDuration = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan FinalRoundStartDuration = TimeSpan.FromSeconds(3);
    private readonly ITextLocalizer _text;
    private readonly TimeProvider _clock;
    private readonly MatchRoster _roster;
    private long? _roundPreviewStarted;
    private long? _roundStartAt;
    private TimeSpan _roundStartDelay;
    private int _announcedRound;
    private int? _totalRounds;
    private bool _isRoundStartVisible;
    private IReadOnlyList<MatchRoundSummary> _roundSummaries = Array.Empty<MatchRoundSummary>();
    private IReadOnlyList<MatchRoundResultRow> _rounds = Array.Empty<MatchRoundResultRow>();
    private MatchRoundResultRow? _selectedRound;
    private Guid? _localPlayerId;
    private IReadOnlyList<MatchBoardPlayer> _players = Array.Empty<MatchBoardPlayer>();
    private IReadOnlyList<Guid> _winnerIds = Array.Empty<Guid>();
    private MatchTowerResult? _selectedTower;
    private MatchTowerResult? _latestTower;
    private MatchTowerResult? _finalTower;
    private IReadOnlyList<MatchFinalStandingRow> _finalStandings = Array.Empty<MatchFinalStandingRow>();
    private MatchEndReason _endReason;
    private string[] _winnerNames = Array.Empty<string>();
    private bool _isExpanded;
    private int? _rewardRound;
    private bool _sharedRoundReward;

    public IReadOnlyList<MatchRoundSummary> RoundSummaries => _roundSummaries;

    public IReadOnlyList<MatchRoundResultRow> Rounds
    {
        get
        {
            return _rounds;
        }
        private set
        {
            SetProperty(ref _rounds, value);
        }
    }

    public MatchRoundResultRow? SelectedRound
    {
        get
        {
            return _selectedRound;
        }
        set
        {
            if (SetProperty(ref _selectedRound, value))
            {
                _selectedTower = BuildRoundTower(SelectedScores);
                OnPropertyChanged(nameof(SelectedScores));
                RefreshStandingsDetails();
                OnPropertyChanged(nameof(SelectedTower));
                OnPropertyChanged(nameof(HasSelectedTower));
                OnPropertyChanged(nameof(SelectedTowerCaption));
                RefreshRoundMessages();
            }
        }
    }

    public IReadOnlyList<MatchRoundPlayerScore> SelectedScores =>
        SelectedRound?.Scores ?? Array.Empty<MatchRoundPlayerScore>();

    public IReadOnlyList<MatchRoundStandingRow> RoundStandings => BuildRoundStandings();
    public bool IsRoundCloserVisible => !IsGlobalClosureVisible && SelectedRound?.ClosedByPlayerId is not null;
    public string RoundCloserText
    {
        get
        {
            MatchRoundPlayerScore? closer = SelectedScores.FirstOrDefault(score =>
                score.PlayerId == SelectedRound?.ClosedByPlayerId);
            return closer is null ? string.Empty : string.Format(_text.Get("Match.Results.HandClosed"),
                closer.PlayerUsername);
        }
    }
    public string RoundFloorsText => _text.Get("Match.Results.RoundFloors");
    public string FinalFloorsText => _text.Get("Match.Results.FinalFloors");
    public string FinalBuiltFloorsText => _text.Get("Match.Results.FinalBuiltFloors");
    public string AccumulatedFloorsText => _text.Get("Match.Results.AccumulatedFloors");
    public string RoundLeaderText => _text.Get("Match.Results.RoundLeader");

    public MatchTowerResult? SelectedTower => _selectedTower;
    public bool HasSelectedTower => SelectedTower is not null;
    public string SelectedTowerCaption => FormatTower(SelectedTower);

    public MatchTowerResult? LatestTower => _latestTower;
    public bool IsLatestTowerVisible => !HasFinalResult && LatestTower is not null;
    public string LatestTowerCaption => FormatTower(LatestTower);

    public MatchTowerResult? FinalTower => _finalTower;
    public bool HasFinalTower => _finalTower is not null;
    public string FinalTowerCaption => FormatTower(_finalTower);
    public IReadOnlyList<MatchFinalStandingRow> FinalStandings => _finalStandings;

    public bool IsExpanded
    {
        get
        {
            return _isExpanded;
        }
        set
        {
            if (SetProperty(ref _isExpanded, value))
            {
                _roundPreviewStarted = null;
                RefreshRoundPreviewPresentation();
            }
        }
    }

    public bool HasLocalInversionAward => _rewardRound.HasValue && !HasFinalResult;
    public bool IsRoundRewardVisible => HasLocalInversionAward && SelectedRound?.RoundNumber == _rewardRound;
    public bool IsGlobalClosureVisible => SelectedRound?.IsClosedWithoutMoves == true;
    public string RoundRewardTitle => _text.Get("Match.Results.InversionAwarded");
    public string RoundRewardDetail =>
        _text.Get(_sharedRoundReward ? "Match.Results.InversionShared" : "Match.Results.InversionWinner");
    public string GlobalClosureDetail => _text.Get("Match.Results.GlobalClosure");

    public bool HasRoundSummaries => _roundSummaries.Count > 0;
    public bool IsRoundSummaryVisible => HasRoundSummaries && !HasFinalResult;
    public bool IsRoundSummaryOpen => IsRoundSummaryVisible && IsExpanded;
    public bool IsAutomaticRoundPreviewVisible => IsRoundSummaryOpen && _roundPreviewStarted.HasValue;
    public bool IsRoundStartVisible => _isRoundStartVisible;
    public bool IsFinalRoundStart => _totalRounds == _announcedRound;
    public string RoundStartTitle => IsFinalRoundStart ? _text.Get("Match.RoundStart.Final")
        : string.Format(_text.Get("Match.RoundStart.Number"), _announcedRound, _totalRounds);
    public string NextRoundText => _totalRounds.HasValue
        ? string.Format(_text.Get("Match.RoundStart.Next"), RoundStartTitle) : string.Empty;
    public string RoundHeightText => _text.Get("Match.RoundStart.Height");
    public string RoundBonusText => _text.Get("Match.RoundStart.Bonus");
    public IReadOnlyList<MatchRoundStandingRow> PreviewStandings =>
        _rounds.Count > 0 && _rounds[^1] is { } round ? BuildRoundStandings(round.Scores) : [];
    public bool AreRoundDetailsVisible => IsRoundSummaryOpen && !_roundPreviewStarted.HasValue;
    public bool HasResults => HasRoundSummaries || HasFinalResult;
    public bool HasFinalResult => _endReason != MatchEndReason.None;
    public bool IsAbandonment => _endReason == MatchEndReason.Abandonment;
    public bool IsEarlyAbandonment => IsAbandonment && !HasRoundSummaries;
    public bool IsLocalWinner => _finalStandings.Any(row => row.IsLocal && row.IsWinner);
    public bool IsLocalDefeat => !IsAbandonment && _finalStandings.Any(row => row.IsWinner)
        && _finalStandings.Any(row => row.IsLocal && row.Position.HasValue && !row.IsWinner);
    public string HeaderText => HasFinalResult || !HasRoundSummaries ? _text.Get("Match.Results.Title")
        : string.Format(_text.Get("Match.Results.RoundClosed"), _roundSummaries[^1].RoundNumber);
    public string WinnerText => _winnerNames.Length switch
    {
        0 => string.Empty,
        1 => string.Format(_text.Get("Match.Results.Winner"), _winnerNames[0]),
        _ => string.Format(_text.Get("Match.Results.Winners"), string.Join(", ", _winnerNames))
    };

    public string ResultTitle => _text.Get(GetResultTitleKey());
    public string ResultDetail => IsEarlyAbandonment ? _text.Get("Match.Results.EarlyAbandonmentDetail") : WinnerText;
    public string LocalPlayerText => _text.Get("Match.Results.You");
    public string WinnerIconText => _text.Get("Match.Results.WinnerIcon");
    public string PersonalTowerText => _text.Get("Match.Results.PersonalTower");
    public string FinalTowerText => _text.Get("Match.Results.FinalTower");
    public string StandingsText => _text.Get(IsEarlyAbandonment ? "Match.Players" : "Match.Results.Standings");
    public string SelectRoundText => _text.Get("Match.Results.SelectRound");
    public string PlayerText => _text.Get("Match.Results.Player");
    public string FloorsText => _text.Get("Match.Results.Floors");
    public string BonusText => _text.Get("Match.Results.Bonus");
    public string TotalText => _text.Get("Match.Results.Total");

    internal MatchResultsViewModel(ITextLocalizer text, TimeProvider? clock = null, MatchRoster? roster = null)
    {
        _text = text;
        _clock = clock ?? TimeProvider.System;
        _roster = roster ?? new MatchRoster();
    }

    internal void SetRoundReward(int? currentRound, bool eligible)
    {
        int? rewardRound = null;
        bool shared = false;
        if (eligible && !HasFinalResult && _roundSummaries.Count > 0
            && _roundSummaries[^1] is { Players.Count: > 0 } previous && currentRound == previous.RoundNumber + 1)
        {
            int maximum = previous.Players.Max(player => player.FloorsBuilt);
            MatchRoundPlayerScore[] leaders = previous.Players.Where(player => player.FloorsBuilt == maximum).ToArray();
            if (leaders.Any(player => player.PlayerId == _localPlayerId))
            {
                rewardRound = previous.RoundNumber;
                shared = leaders.Length > 1;
            }
        }

        if (_rewardRound != rewardRound || _sharedRoundReward != shared)
        {
            _rewardRound = rewardRound;
            _sharedRoundReward = shared;
            RefreshRoundMessages();
        }
    }

    internal void ApplyGroups(MatchSyncUpdate update, Guid? localPlayerId, bool announce = true)
    {
        if (update.Players is { } rosterUpdate)
        {
            _players = rosterUpdate;
            _roster.Update(rosterUpdate);
        }
        IReadOnlyList<MatchRoundSummary> rounds = update.Rounds ?? _roundSummaries;
        bool newRound = rounds.Count > _roundSummaries.Count;
        bool identityChanged = _localPlayerId != localPlayerId;
        _localPlayerId = localPlayerId;
        if (identityChanged || (update.Rounds is not null && !ReferenceEquals(rounds, _roundSummaries)))
        {
            UpdateRoundSummaries(rounds);
        }

        ApplyOutcome(update, identityChanged);
        if (update.Players is not null)
        {
            RefreshStandingsDetails();
        }
        if (announce)
        {
            ShowLatestRoundPreview(newRound);
        }

        UpdateRoundAnnouncement(update.Turn, announce);

        OnPropertyChanged(nameof(IsRoundSummaryVisible));
        RefreshRoundPreviewPresentation();
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HeaderText));
        OnPropertyChanged(nameof(PreviewStandings));
    }

    public void ToggleRoundSummary()
    {
        if (IsRoundSummaryVisible)
        {
            if (IsAutomaticRoundPreviewVisible)
            {
                _roundPreviewStarted = null;
                RefreshRoundPreviewPresentation();
            }
            else
            {
                IsExpanded = !IsExpanded;
            }
        }
    }

    internal void UpdateRoundPreview()
    {
        if (_roundPreviewStarted is long started && _clock.GetElapsedTime(started) >= RoundPreviewDuration)
        {
            IsExpanded = false;
        }

        UpdateRoundStart();
    }

    private void UpdateRoundAnnouncement(MatchTurn? turn, bool announce)
    {
        bool canAnnounce = announce && !HasFinalResult && turn?.IsInfrastructureSuspended != true;
        if (!canAnnounce)
        {
            StopRoundAnnouncements();
        }

        if (turn?.RoundNumber is int round && round > _announcedRound)
        {
            _announcedRound = round;
            _totalRounds = turn.TotalRounds;
            if (canAnnounce && _totalRounds.HasValue)
            {
                _roundStartAt = _clock.GetTimestamp();
                _roundStartDelay = IsAutomaticRoundPreviewVisible ? RoundPreviewDuration : TimeSpan.Zero;
            }

            RefreshRoundStartText();
        }

        UpdateRoundStart();
    }

    internal void StopRoundAnnouncements()
    {
        _roundStartAt = null;
        if (IsAutomaticRoundPreviewVisible)
        {
            IsExpanded = false;
        }

        UpdateRoundStart();
    }

    private void UpdateRoundStart()
    {
        bool visible = _roundStartAt is long started && !AreRoundDetailsVisible
            && IsIntroTime(_clock.GetElapsedTime(started));
        SetProperty(ref _isRoundStartVisible, visible, nameof(IsRoundStartVisible));
    }

    private bool IsIntroTime(TimeSpan elapsed)
    {
        TimeSpan duration = IsFinalRoundStart ? FinalRoundStartDuration : RoundStartDuration;
        return elapsed >= _roundStartDelay && elapsed < _roundStartDelay + duration;
    }

    private void RefreshRoundStartText()
    {
        OnPropertyChanged(nameof(IsFinalRoundStart));
        OnPropertyChanged(nameof(RoundStartTitle));
        OnPropertyChanged(nameof(NextRoundText));
    }

    internal void Reset()
    {
        _localPlayerId = null;
        _players = Array.Empty<MatchBoardPlayer>();
        _roster.Clear();
        _winnerIds = Array.Empty<Guid>();
        _rewardRound = null;
        _announcedRound = 0;
        _totalRounds = null;
        _roundStartAt = null;
        UpdateRoundStart();
        _sharedRoundReward = false;
        _roundSummaries = Array.Empty<MatchRoundSummary>();
        BuildRoundOptions(null);
        _endReason = MatchEndReason.None;
        _winnerNames = Array.Empty<string>();
        _latestTower = null;
        _finalTower = null;
        _finalStandings = Array.Empty<MatchFinalStandingRow>();
        IsExpanded = false;
        OnPropertyChanged(nameof(HasRoundSummaries));
        OnPropertyChanged(nameof(IsRoundSummaryVisible));
        OnPropertyChanged(nameof(IsRoundSummaryOpen));
        RefreshFinalResult();
        OnPropertyChanged(nameof(HasResults));
        OnPropertyChanged(nameof(HeaderText));
    }

    internal void RefreshLocalization()
    {
        BuildRoundOptions(SelectedRound?.RoundNumber);
        OnPropertyChanged(nameof(HeaderText));
        RefreshRoundStartText();
        OnPropertyChanged(nameof(RoundHeightText));
        OnPropertyChanged(nameof(RoundBonusText));
        OnPropertyChanged(nameof(WinnerText));
        OnPropertyChanged(nameof(ResultTitle));
        OnPropertyChanged(nameof(ResultDetail));
        OnPropertyChanged(nameof(LocalPlayerText));
        OnPropertyChanged(nameof(WinnerIconText));
        OnPropertyChanged(nameof(PersonalTowerText));
        OnPropertyChanged(nameof(FinalTowerText));
        OnPropertyChanged(nameof(StandingsText));
        OnPropertyChanged(nameof(FinalTowerCaption));
        RefreshLatestTower();
        OnPropertyChanged(nameof(SelectRoundText));
        OnPropertyChanged(nameof(PlayerText));
        OnPropertyChanged(nameof(FloorsText));
        OnPropertyChanged(nameof(BonusText));
        OnPropertyChanged(nameof(TotalText));
        OnPropertyChanged(nameof(RoundLeaderText));
        OnPropertyChanged(nameof(RoundFloorsText));
        OnPropertyChanged(nameof(FinalFloorsText));
        OnPropertyChanged(nameof(FinalBuiltFloorsText));
        OnPropertyChanged(nameof(AccumulatedFloorsText));
        RefreshStandingsDetails();
    }

    private void RefreshRoundMessages()
    {
        OnPropertyChanged(nameof(HasLocalInversionAward));
        OnPropertyChanged(nameof(IsRoundRewardVisible));
        OnPropertyChanged(nameof(IsGlobalClosureVisible));
        OnPropertyChanged(nameof(RoundRewardTitle));
        OnPropertyChanged(nameof(RoundRewardDetail));
        OnPropertyChanged(nameof(GlobalClosureDetail));
    }

    private void ApplyOutcome(MatchSyncUpdate update, bool identityChanged)
    {
        MatchEndReason previous = _endReason;
        if (update.Turn is { } turn)
        {
            _endReason = turn.EndReason;
            _winnerIds = turn.WinnerIds;
        }

        if (HasFinalResult && (identityChanged || update.Turn is not null
            || update.Players is not null || update.Rounds is not null))
        {
            ApplyFinalResult(_players, _winnerIds);
            if (previous == MatchEndReason.None)
            {
                IsExpanded = true;
                _roundPreviewStarted = null;
            }
        }
        else if (previous != _endReason)
        {
            _finalStandings = Array.Empty<MatchFinalStandingRow>();
            _winnerNames = Array.Empty<string>();
            _finalTower = null;
            RefreshFinalResult();
        }
    }

    private void ShowLatestRoundPreview(bool newRound)
    {
        if (newRound && !HasFinalResult)
        {
            if (!IsExpanded)
            {
                IsExpanded = true;
                _roundPreviewStarted = _clock.GetTimestamp();
            }
            else if (_roundPreviewStarted.HasValue)
            {
                _roundPreviewStarted = _clock.GetTimestamp();
            }
        }
    }

    private void RefreshRoundPreviewPresentation()
    {
        OnPropertyChanged(nameof(IsRoundSummaryOpen));
        OnPropertyChanged(nameof(IsAutomaticRoundPreviewVisible));
        OnPropertyChanged(nameof(AreRoundDetailsVisible));
    }

    private void UpdateRoundSummaries(IReadOnlyList<MatchRoundSummary> summaries)
    {
        int? selectedRound = SelectedRound?.RoundNumber;
        bool reviewingEarlierRound = _roundSummaries.Count > 0 && selectedRound.HasValue
            && selectedRound.Value != _roundSummaries[^1].RoundNumber;
        _roundSummaries = summaries;
        _latestTower = _roundSummaries.Count == 0 ? null : BuildRoundTower(_roundSummaries[^1].Players);
        BuildRoundOptions(reviewingEarlierRound ? selectedRound : null);
        OnPropertyChanged(nameof(HasRoundSummaries));
        RefreshLatestTower();
    }

    private MatchTowerResult? BuildRoundTower(IReadOnlyList<MatchRoundPlayerScore> scores)
    {
        MatchRoundPlayerScore? personal = scores.FirstOrDefault(score => score.PlayerId == _localPlayerId);
        MatchTowerResult? result = null;
        if (personal is not null)
        {
            int tallest = scores.Max(score => score.FloorsBuilt);
            result = new MatchTowerResult((personal.FloorsBuilt, personal.BonusFloors, personal.TotalFloors),
                tallest, includeBonusInDrawing: false);
        }

        return result;
    }

    private string FormatTower(MatchTowerResult? tower)
    {
        return tower is null ? string.Empty : string.Format(_text.Get("Match.Results.TowerCaption"),
            tower.BuiltFloors, tower.BonusFloors, tower.TotalFloors);
    }

    private void ApplyFinalResult(IReadOnlyList<MatchBoardPlayer> players, IReadOnlyList<Guid> winnerIds)
    {
        IReadOnlyList<Guid> winners = IsEarlyAbandonment ? Array.Empty<Guid>() : winnerIds;
        Dictionary<Guid, string> names = players.ToDictionary(
            player => player.PlayerId, player => player.Username);
        _winnerNames = winners.Select(id => names.GetValueOrDefault(id))
            .OfType<string>().Where(name => !string.IsNullOrWhiteSpace(name)).ToArray();
        Dictionary<Guid, (int Built, int Bonus)?> towerFloors = players.ToDictionary(
            player => player.PlayerId, ReadFinalTowerFloors);
        int tallest = towerFloors.Values.Select(floors => floors?.Built ?? 0).DefaultIfEmpty().Max();
        _finalStandings = players.Select((player, seat) => BuildFinalStanding(player, seat,
                (winners.Contains(player.PlayerId), tallest, towerFloors[player.PlayerId]?.Built)))
            .OrderBy(row => row.Position ?? int.MaxValue)
            .ThenByDescending(row => row.IsWinner)
            .ThenByDescending(row => row.TotalFloors)
            .ToArray();
        _finalTower = IsEarlyAbandonment ? null : BuildFinalTower(players, towerFloors);
        RefreshFinalResult();
    }

    private MatchFinalStandingRow BuildFinalStanding(MatchBoardPlayer player, int seat,
        (bool Winner, int Tallest, int? BuiltFloors) result)
    {
        return new MatchFinalStandingRow
        {
            Position = IsEarlyAbandonment ? null : player.FinalPosition,
            Username = player.Username,
            Avatar = AvatarCatalog.Resolve(player.AvatarId),
            TowerBrush = _roster.GetBrush(player.PlayerId, seat),
            TowerHeight = MatchTowerResult.GetRelativeHeight(result.BuiltFloors ?? 0, result.Tallest),
            BuiltFloors = result.BuiltFloors,
            TotalFloors = player.GlobalFloors,
            IsWinner = result.Winner,
            IsLocal = player.PlayerId == _localPlayerId
        };
    }

    private MatchRoundStandingRow[] BuildRoundStandings()
    {
        return BuildRoundStandings(SelectedScores);
    }

    private MatchRoundStandingRow[] BuildRoundStandings(IReadOnlyList<MatchRoundPlayerScore> scores)
    {
        int tallest = scores.Count == 0 ? 0 : scores.Max(score => score.FloorsBuilt);
        return scores.Select((score, index) => BuildRoundStanding(score, index, tallest)).ToArray();
    }

    private MatchRoundStandingRow BuildRoundStanding(MatchRoundPlayerScore score, int index, int tallest)
    {
        MatchBoardPlayer? player = _roster.Find(score.PlayerId);
        return new MatchRoundStandingRow
        {
            Username = score.PlayerUsername,
            Avatar = AvatarCatalog.Resolve(player?.AvatarId),
            TowerBrush = _roster.GetBrush(score.PlayerId, index),
            TowerHeight = MatchTowerResult.GetRelativeHeight(score.FloorsBuilt, tallest),
            FloorsBuilt = score.FloorsBuilt,
            BonusFloors = score.BonusFloors,
            TotalFloors = score.TotalFloors,
            IsRoundLeader = score.FloorsBuilt > 0 && score.FloorsBuilt == tallest,
            IsLocal = score.PlayerId == _localPlayerId
        };
    }

    private void RefreshStandingsDetails()
    {
        OnPropertyChanged(nameof(RoundStandings));
        OnPropertyChanged(nameof(IsRoundCloserVisible));
        OnPropertyChanged(nameof(RoundCloserText));
    }

    private string GetResultTitleKey()
    {
        string key = "Match.Results.Finished";
        if (IsEarlyAbandonment)
        {
            key = "Match.Results.Cancelled";
        }
        else if (IsAbandonment && !_finalStandings.Any(row => row.IsWinner))
        {
            key = "Match.Results.NoWinner";
        }
        else if (IsAbandonment)
        {
            key = IsLocalWinner ? "Match.Results.Abandonment" : "Match.Results.FinishedByAbandonment";
        }
        else if (IsLocalWinner)
        {
            key = _finalStandings.Count(row =>
                row.IsWinner) > 1 ? "Match.Results.SharedVictory" : "Match.Results.Victory";
        }
        else if (IsLocalDefeat)
        {
            key = "Match.Results.Defeat";
        }

        return key;
    }

    private (int Built, int Bonus)? ReadFinalTowerFloors(MatchBoardPlayer player)
    {
        MatchRoundPlayerScore[] scores = _roundSummaries.SelectMany(round => round.Players)
            .Where(score => score.PlayerId == player.PlayerId).ToArray();
        int built = scores.Sum(score => score.FloorsBuilt);
        int bonus = scores.Sum(score => score.BonusFloors);
        return scores.Length > 0 && built + bonus == player.GlobalFloors ? (built, bonus) : null;
    }

    private MatchTowerResult? BuildFinalTower(IReadOnlyList<MatchBoardPlayer> players,
        Dictionary<Guid, (int Built, int Bonus)?> towerFloors)
    {
        MatchBoardPlayer? local = players.FirstOrDefault(player => player.PlayerId == _localPlayerId);
        MatchTowerResult? result = null;
        if (local is not null && towerFloors[local.PlayerId] is { } floors)
        {
            result = new MatchTowerResult((floors.Built, floors.Bonus, local.GlobalFloors),
                players.Max(player => player.GlobalFloors), includeBonusInDrawing: true);
        }

        return result;
    }

    private void RefreshLatestTower()
    {
        OnPropertyChanged(nameof(LatestTower));
        OnPropertyChanged(nameof(LatestTowerCaption));
        OnPropertyChanged(nameof(IsLatestTowerVisible));
    }

    private void RefreshFinalResult()
    {
        OnPropertyChanged(nameof(HasFinalResult));
        OnPropertyChanged(nameof(IsAbandonment));
        OnPropertyChanged(nameof(IsEarlyAbandonment));
        OnPropertyChanged(nameof(IsLocalWinner));
        OnPropertyChanged(nameof(IsLocalDefeat));
        OnPropertyChanged(nameof(WinnerText));
        OnPropertyChanged(nameof(ResultTitle));
        OnPropertyChanged(nameof(ResultDetail));
        OnPropertyChanged(nameof(StandingsText));
        OnPropertyChanged(nameof(FinalTower));
        OnPropertyChanged(nameof(HasFinalTower));
        OnPropertyChanged(nameof(FinalTowerCaption));
        OnPropertyChanged(nameof(FinalStandings));
        RefreshLatestTower();
    }

    private void BuildRoundOptions(int? selectedRoundNumber)
    {
        Rounds = _roundSummaries.Reverse().Select(round => new MatchRoundResultRow(
            round.RoundNumber, string.Format(_text.Get("Match.Results.RoundOption"), round.RoundNumber),
            round.Players) { IsClosedWithoutMoves = round.IsClosedWithoutMoves,
                ClosedByPlayerId = round.ClosedByPlayerId })
                .ToArray();
        SelectedRound = Rounds.FirstOrDefault(round => round.RoundNumber == selectedRoundNumber)
            ?? (Rounds.Count > 0 ? Rounds[0] : null);
    }
}

using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchResultsViewModelTests
{
    [Fact]
    public void ObserveMatchChannelLoss_AfterFinalResult_ShowsResultConnectionNotice()
    {
        MatchViewModel match = new(new ResultsText());
        match.Results.ApplyBoard(new MatchObservation { EndReason = MatchEndReason.Completed });

        match.ObserveMatchChannelLoss();

        Assert.True(match.IsResultConnectionLost);
    }

    [Fact]
    public void ObserveMatchChannelLoss_AfterFinalResult_DoesNotRequestBoardRecovery()
    {
        MatchViewModel match = new(new ResultsText());
        match.Results.ApplyBoard(new MatchObservation { EndReason = MatchEndReason.Completed });

        match.ObserveMatchChannelLoss();

        Assert.False(match.IsReconnectRequired);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_ConfirmsHasResults()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);

        Assert.True(results.HasResults);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_RejectsHasFinalResult()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);

        Assert.False(results.HasFinalResult);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_ConfirmsIsRoundSummaryOpen()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);

        Assert.True(results.IsRoundSummaryOpen);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_MatchesHeaderText()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);

        Assert.Equal("Ronda 1 finalizada", results.HeaderText);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_HasOneSelectedScores()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);
        MatchRoundPlayerScore score = Assert.Single(results.SelectedScores);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_MatchesPlayerUsername()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);
        MatchRoundPlayerScore score = results.SelectedScores[0];

        Assert.Equal("Ana", score.PlayerUsername);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_MatchesFloorsBuilt()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);
        MatchRoundPlayerScore score = results.SelectedScores[0];

        Assert.Equal(5, score.FloorsBuilt);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_MatchesBonusFloors()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);
        MatchRoundPlayerScore score = results.SelectedScores[0];

        Assert.Equal(10, score.BonusFloors);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_MatchesTotalFloors()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);
        MatchRoundPlayerScore score = results.SelectedScores[0];

        Assert.Equal(15, score.TotalFloors);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_ConfirmsResultsIsRoundSummaryOpen()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);
        _ = results.SelectedScores[0];

        clock.Advance(TimeSpan.FromSeconds(3));
        results.UpdateRoundPreview();

        Assert.True(results.IsRoundSummaryOpen);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_RejectsIsRoundSummaryOpen()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);
        _ = results.SelectedScores[0];

        clock.Advance(TimeSpan.FromSeconds(3));
        results.UpdateRoundPreview();
        results.ApplyBoard(board);
        clock.Advance(TimeSpan.FromSeconds(1));
        results.UpdateRoundPreview();

        Assert.False(results.IsRoundSummaryOpen);
    }

    [Theory]
    [InlineData(1, 4, "Ronda 1 de 4")]
    [InlineData(4, 4, "Ronda final")]
    public void ApplyGroups_RoundStarts_UsesTheServerRoundCount(int round, int total, string title)
    {
        MatchResultsViewModel results = new(new ResultsText(), new PreviewClock());
        MatchSyncUpdate update = new() { Turn = new MatchTurn { RoundNumber = round, TotalRounds = total } };

        results.ApplyGroups(update, null);

        Assert.Equal(title, results.RoundStartTitle);
    }

    [Theory]
    [InlineData(1, 1999, true)]
    [InlineData(1, 2000, false)]
    [InlineData(3, 2999, true)]
    [InlineData(3, 3000, false)]
    public void UpdateRoundPreview_RoundStarts_HonorsItsExactDuration(int round, int milliseconds, bool visible)
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchSyncUpdate update = new() { Turn = new MatchTurn { RoundNumber = round, TotalRounds = 3 } };
        results.ApplyGroups(update, null);
        clock.Advance(TimeSpan.FromMilliseconds(milliseconds));

        results.UpdateRoundPreview();

        Assert.Equal(visible, results.IsRoundStartVisible);
    }

    [Fact]
    public void ApplyGroups_RecoveredRound_DoesNotAnnounceOnRepeatedDelta()
    {
        MatchResultsViewModel results = new(new ResultsText(), new PreviewClock());
        MatchSyncUpdate update = new() { Turn = new MatchTurn { RoundNumber = 2, TotalRounds = 3 } };
        results.ApplyGroups(update, null, announce: false);

        results.ApplyGroups(update, null);

        Assert.False(results.IsRoundStartVisible);
    }

    [Fact]
    public void UpdateRoundPreview_ConfirmedSummaryEnds_RevealsTheNextRound()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchSyncUpdate update = new()
        {
            Turn = new MatchTurn { RoundNumber = 2, TotalRounds = 3 },
            Rounds = [CreateRound(1, (5, 10), 15)]
        };
        results.ApplyGroups(update, null);
        clock.Advance(TimeSpan.FromSeconds(4));

        results.UpdateRoundPreview();

        Assert.True(results.IsRoundStartVisible);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_ConfirmsShowRoundSummary()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);
        _ = results.SelectedScores[0];

        clock.Advance(TimeSpan.FromSeconds(6));
        results.UpdateRoundPreview();
        results.ApplyBoard(board);
        clock.Advance(TimeSpan.FromSeconds(1));
        results.UpdateRoundPreview();

        Assert.True(results.IsRoundSummaryVisible);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_ScoreConfirmsIsRoundSummaryOpen()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);
        _ = results.SelectedScores[0];

        clock.Advance(TimeSpan.FromSeconds(6));
        results.UpdateRoundPreview();
        results.ApplyBoard(board);
        clock.Advance(TimeSpan.FromSeconds(1));
        results.UpdateRoundPreview();

        results.ToggleRoundSummary();
        clock.Advance(TimeSpan.FromSeconds(7));
        results.UpdateRoundPreview();

        Assert.True(results.IsRoundSummaryOpen);
    }

    [Fact]
    public void ApplyBoard_RoundCloses_RejectsResultsIsRoundSummaryOpen()
    {
        PreviewClock clock = new();
        MatchResultsViewModel results = new(new ResultsText(), clock);
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        MatchObservation board = new() { RoundNumber = 2, RoundSummaries = { round } };

        results.ApplyBoard(board);
        _ = results.SelectedScores[0];

        clock.Advance(TimeSpan.FromSeconds(6));
        results.UpdateRoundPreview();
        results.ApplyBoard(board);
        clock.Advance(TimeSpan.FromSeconds(1));
        results.UpdateRoundPreview();

        results.ToggleRoundSummary();
        clock.Advance(TimeSpan.FromSeconds(7));
        results.UpdateRoundPreview();
        results.ToggleRoundSummary();

        Assert.False(results.IsRoundSummaryOpen);
    }

    [Fact]
    public void ApplyBoard_UnchangedRounds_MatchesSelectedRound()
    {
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        MatchObservation board = new() { RoundNumber = 3, RoundSummaries = { first, second } };
        results.ApplyBoard(board);

        Assert.Equal(2, results.SelectedRound?.RoundNumber);
    }

    [Fact]
    public void ApplyBoard_UnchangedRounds_MatchesResultsSelectedRound()
    {
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        MatchObservation board = new() { RoundNumber = 3, RoundSummaries = { first, second } };
        results.ApplyBoard(board);
        results.SelectedRound = results.Rounds.Single(row => row.RoundNumber == 1);

        results.ApplyBoard(board);
        results.RefreshLocalization();

        Assert.Equal(1, results.SelectedRound?.RoundNumber);
    }

    [Fact]
    public void ApplyBoard_UnchangedRounds_MatchesTotalFloors()
    {
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        MatchObservation board = new() { RoundNumber = 3, RoundSummaries = { first, second } };
        results.ApplyBoard(board);
        results.SelectedRound = results.Rounds.Single(row => row.RoundNumber == 1);

        results.ApplyBoard(board);
        results.RefreshLocalization();

        Assert.Equal(15, results.SelectedScores[0].TotalFloors);
    }

    [Fact]
    public void ApplyBoard_UnchangedRounds_HasOneSelectedScores()
    {
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        MatchObservation board = new() { RoundNumber = 3, RoundSummaries = { first, second } };
        results.ApplyBoard(board);
        results.SelectedRound = results.Rounds.Single(row => row.RoundNumber == 1);

        results.ApplyBoard(board);
        results.RefreshLocalization();

        Assert.Single(results.SelectedScores);
    }

    [Fact]
    public void ApplyBoard_NewRoundWhileReviewingEarlierRound_MatchesSelectedRound()
    {
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        MatchRoundSummary third = CreateRound(3, (2, 0), 21);
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } });
        results.SelectedRound = results.Rounds.Single(row => row.RoundNumber == 1);

        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second, third } });

        Assert.Equal(1, results.SelectedRound?.RoundNumber);
    }

    [Fact]
    public void ApplyBoard_NewRoundWhileReviewingEarlierRound_MatchesTotalFloors()
    {
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        MatchRoundSummary third = CreateRound(3, (2, 0), 21);
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } });
        results.SelectedRound = results.Rounds.Single(row => row.RoundNumber == 1);

        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second, third } });

        Assert.Equal(15, results.SelectedScores[0].TotalFloors);
    }

    [Fact]
    public void ApplyBoard_NewRoundWhileReviewingEarlierRound_HasOneSelectedScores()
    {
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        MatchRoundSummary third = CreateRound(3, (2, 0), 21);
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } });
        results.SelectedRound = results.Rounds.Single(row => row.RoundNumber == 1);

        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second, third } });

        Assert.Single(results.SelectedScores);
    }

    [Fact]
    public void ApplyBoard_NewRoundWhileReviewingEarlierRound_MatchesRounds()
    {
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        MatchRoundSummary third = CreateRound(3, (2, 0), 21);
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } });
        results.SelectedRound = results.Rounds.Single(row => row.RoundNumber == 1);

        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second, third } });

        Assert.Equal(3, results.Rounds.Count);
    }

    [Fact]
    public void ApplyBoard_CompletedWithJointWinners_ConfirmsHasFinalResult()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { ana, beto },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana" },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto" }
            }
        };

        results.ApplyBoard(board, ana);

        Assert.True(results.HasFinalResult);
    }

    [Fact]
    public void ApplyBoard_CompletedWithJointWinners_ConfirmsIsExpanded()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { ana, beto },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana" },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto" }
            }
        };

        results.ApplyBoard(board, ana);

        Assert.True(results.IsExpanded);
    }

    [Fact]
    public void ApplyBoard_CompletedWithJointWinners_RejectsIsAbandonment()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { ana, beto },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana" },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto" }
            }
        };

        results.ApplyBoard(board, ana);

        Assert.False(results.IsAbandonment);
    }

    [Fact]
    public void ApplyBoard_CompletedWithJointWinners_MatchesWinnerText()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { ana, beto },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana" },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto" }
            }
        };

        results.ApplyBoard(board, ana);

        Assert.Equal("Ganaron Ana, Beto", results.WinnerText);
    }

    [Fact]
    public void ApplyBoard_CompletedWithJointWinners_MatchesResultTitle()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { ana, beto },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana" },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto" }
            }
        };

        results.ApplyBoard(board, ana);

        Assert.Equal("Match.Results.SharedVictory", results.ResultTitle);
    }

    [Fact]
    public void ApplyBoard_CompletedWithJointWinners_ConfirmsIsLocalWinner()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { ana, beto },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana" },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto" }
            }
        };

        results.ApplyBoard(board, ana);

        Assert.True(results.IsLocalWinner);
    }

    [Fact]
    public void ApplyBoard_CompletedWithJointWinners_ExcludesFinalStandings()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { ana, beto },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana" },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto" }
            }
        };

        results.ApplyBoard(board, ana);

        Assert.DoesNotContain(results.FinalStandings, row => !(row.IsWinner));
    }

    [Fact]
    public void ApplyBoard_CompletedWithJointWinners_RejectsIsExpanded()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { ana, beto },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana" },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto" }
            }
        };

        results.ApplyBoard(board, ana);
        results.IsExpanded = false;
        results.ApplyBoard(board, beto);

        Assert.False(results.IsExpanded);
    }

    [Fact]
    public void ApplyBoard_CompletedWithJointWinners_MatchesUsername()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { ana, beto },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana" },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto" }
            }
        };

        results.ApplyBoard(board, ana);
        results.IsExpanded = false;
        results.ApplyBoard(board, beto);

        Assert.Equal("Beto", results.FinalStandings.First(row => row.IsLocal).Username);
    }

    [Fact]
    public void ApplyBoard_CompletedWithJointWinners_HasOneFinalStandings()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { ana, beto },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana" },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto" }
            }
        };

        results.ApplyBoard(board, ana);
        results.IsExpanded = false;
        results.ApplyBoard(board, beto);

        Assert.Single(results.FinalStandings, row => row.IsLocal);
    }

    [Fact]
    public void ApplyBoard_AbandonmentBeforeFirstRound_ConfirmsHasResults()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid winner = Guid.NewGuid();

        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } }
        });

        Assert.True(results.HasResults);
    }

    [Fact]
    public void ApplyBoard_AbandonmentBeforeFirstRound_ConfirmsIsExpanded()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid winner = Guid.NewGuid();

        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } }
        });

        Assert.True(results.IsExpanded);
    }

    [Fact]
    public void ApplyBoard_AbandonmentBeforeFirstRound_ConfirmsIsEarlyAbandonment()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid winner = Guid.NewGuid();

        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } }
        });

        Assert.True(results.IsEarlyAbandonment);
    }

    [Fact]
    public void ApplyBoard_AbandonmentBeforeFirstRound_MatchesResultDetail()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid winner = Guid.NewGuid();

        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } }
        });

        Assert.Equal("Match.Results.EarlyAbandonmentDetail", results.ResultDetail);
    }

    [Fact]
    public void ApplyBoard_AbandonmentBeforeFirstRound_LeavesEmptyWinnerText()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid winner = Guid.NewGuid();

        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } }
        });

        Assert.Empty(results.WinnerText);
    }

    [Fact]
    public void ApplyBoard_AbandonmentBeforeFirstRound_LeavesEmptySelectedScores()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid winner = Guid.NewGuid();

        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } }
        });

        Assert.Empty(results.SelectedScores);
    }

    [Fact]
    public void ApplyBoard_AbandonmentBeforeFirstRound_RejectsHasResults()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid winner = Guid.NewGuid();

        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } }
        });
        results.Reset();

        Assert.False(results.HasResults);
    }

    [Fact]
    public void ApplyBoard_AbandonmentBeforeFirstRound_RejectsIsExpanded()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid winner = Guid.NewGuid();

        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } }
        });
        results.Reset();

        Assert.False(results.IsExpanded);
    }

    [Fact]
    public void ApplyBoard_AbandonmentBeforeFirstRound_LeavesEmptyResultsWinnerText()
    {
        MatchResultsViewModel results = new(new ResultsText());
        Guid winner = Guid.NewGuid();

        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } }
        });
        results.Reset();

        Assert.Empty(results.WinnerText);
    }

    [Fact]
    public void ApplyBoard_EarlierRoundSelected_ConfirmsShowLatestTower()
    {
        Guid local = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        first.Players[0].PlayerId = local;
        second.Players[0].PlayerId = local;
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } }, local);
        results.SelectedRound = results.Rounds.Single(round => round.RoundNumber == 1);

        Assert.True(results.IsLatestTowerVisible);
    }

    [Fact]
    public void ApplyBoard_EarlierRoundSelected_ConfirmsIsRoundSummaryOpen()
    {
        Guid local = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        first.Players[0].PlayerId = local;
        second.Players[0].PlayerId = local;
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } }, local);
        results.SelectedRound = results.Rounds.Single(round => round.RoundNumber == 1);

        Assert.True(results.IsRoundSummaryOpen);
    }

    [Fact]
    public void ApplyBoard_EarlierRoundSelected_MatchesBuiltFloors()
    {
        Guid local = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        first.Players[0].PlayerId = local;
        second.Players[0].PlayerId = local;
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } }, local);
        results.SelectedRound = results.Rounds.Single(round => round.RoundNumber == 1);

        Assert.Equal(4, TestValue.Require(results.LatestTower).BuiltFloors);
    }

    [Fact]
    public void ApplyBoard_EarlierRoundSelected_MatchesBonusFloors()
    {
        Guid local = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        first.Players[0].PlayerId = local;
        second.Players[0].PlayerId = local;
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } }, local);
        results.SelectedRound = results.Rounds.Single(round => round.RoundNumber == 1);

        Assert.Equal(10, TestValue.Require(results.SelectedTower).BonusFloors);
    }

    [Fact]
    public void ApplyBoard_EarlierRoundSelected_RejectsIsBonus()
    {
        Guid local = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        first.Players[0].PlayerId = local;
        second.Players[0].PlayerId = local;
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } }, local);
        results.SelectedRound = results.Rounds.Single(round => round.RoundNumber == 1);

        Assert.False(TestValue.Require(results.SelectedTower).Segments[0].IsBonus);
    }

    [Fact]
    public void ApplyBoard_EarlierRoundSelected_HasOneSegments()
    {
        Guid local = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        first.Players[0].PlayerId = local;
        second.Players[0].PlayerId = local;
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } }, local);
        results.SelectedRound = results.Rounds.Single(round => round.RoundNumber == 1);

        Assert.Single(TestValue.Require(results.SelectedTower).Segments);
    }

    [Fact]
    public void ApplyBoard_EarlierRoundSelected_MatchesTotalFloors()
    {
        Guid local = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchRoundSummary first = CreateRound(1, (5, 10), 15);
        MatchRoundSummary second = CreateRound(2, (4, 0), 19);
        first.Players[0].PlayerId = local;
        second.Players[0].PlayerId = local;
        results.ApplyBoard(new MatchObservation { RoundSummaries = { first, second } }, local);
        results.SelectedRound = results.Rounds.Single(round => round.RoundNumber == 1);

        Assert.Equal(15, TestValue.Require(results.SelectedTower).TotalFloors);
    }

    private sealed class PreviewClock : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override long GetTimestamp()
        {
            return _timestamp;
        }

        public void Advance(TimeSpan duration)
        {
            _timestamp += duration.Ticks;
        }
    }

    [Fact]
    public void ApplyBoard_FinalStandings_ConfirmsIsExpanded()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.True(results.IsExpanded);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_RejectsShowLatestTower()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.False(results.IsLatestTowerVisible);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_MatchesFinalStandings()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Equal(new int?[] { 1, 2 }, results.FinalStandings.Select(row => row.Position));
    }

    [Fact]
    public void ApplyBoard_FinalStandings_ConfirmsIsWinner()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.True(results.FinalStandings[0].IsWinner);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_MatchesResultTitle()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Equal("Match.Results.Defeat", results.ResultTitle);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_MatchesResultDetail()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Equal("Ganó Beto", results.ResultDetail);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_MatchesUsername()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Equal("Ana", results.FinalStandings.First(row => row.IsLocal).Username);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_HasOneFinalStandings()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Single(results.FinalStandings, row => row.IsLocal);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_MatchesBuiltFloors()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Equal(5, TestValue.Require(results.FinalTower).BuiltFloors);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_MatchesSingleBuiltFloors()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Equal(5, results.FinalStandings.First(row => row.IsLocal).BuiltFloors);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_MatchesTowerHeight()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Equal(108, results.FinalStandings.First(row => row.IsLocal).TowerHeight);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_LeavesUnsetBuiltFloors()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Null(results.FinalStandings[0].BuiltFloors);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_MatchesBonusFloors()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Equal(10, TestValue.Require(results.FinalTower).BonusFloors);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_MatchesTotalFloors()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Equal(15, TestValue.Require(results.FinalTower).TotalFloors);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_IncludesSegments()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);

        Assert.Contains(TestValue.Require(results.FinalTower).Segments, segment => segment.IsBonus);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_MatchesResultsResultTitle()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);
        results.ApplyBoard(board, beto);

        Assert.Equal("Match.Results.Victory", results.ResultTitle);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_ConfirmsIsLocalWinner()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);
        results.ApplyBoard(board, beto);

        Assert.True(results.IsLocalWinner);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_ResultsMatchesResultTitle()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);
        results.ApplyBoard(board, beto);
        results.ApplyBoard(board, Guid.NewGuid());

        Assert.Equal("Match.Results.Finished", results.ResultTitle);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_RejectsIsLocalDefeat()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);
        results.ApplyBoard(board, beto);
        results.ApplyBoard(board, Guid.NewGuid());

        Assert.False(results.IsLocalDefeat);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_ResultsMatchesResultTitle22()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);
        results.ApplyBoard(board, beto);
        results.ApplyBoard(board, Guid.NewGuid());
        board.Players[0].FinalPosition = null;
        results.ApplyBoard(board, ana);

        Assert.Equal("Match.Results.Finished", results.ResultTitle);
    }

    [Fact]
    public void ApplyBoard_FinalStandings_RejectsResultsIsLocalDefeat()
    {
        Guid ana = Guid.NewGuid();
        Guid beto = Guid.NewGuid();
        MatchRoundSummary round = CreateRound(1, (5, 10), 15);
        round.Players[0].PlayerId = ana;
        MatchObservation board = new()
        {
            EndReason = MatchEndReason.Completed,
            WinnerIds = { beto },
            RoundSummaries = { round },
            Players =
            {
                new MatchBoardPlayer { PlayerId = ana, Username = "Ana", GlobalFloors = 15, FloorsBuilt = 99,
                    FinalPosition = 2 },
                new MatchBoardPlayer { PlayerId = beto, Username = "Beto", GlobalFloors = 15, FinalPosition = 1 }
            }
        };

        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(board, ana);
        results.ApplyBoard(board, beto);
        results.ApplyBoard(board, Guid.NewGuid());
        board.Players[0].FinalPosition = null;
        results.ApplyBoard(board, ana);

        Assert.False(results.IsLocalDefeat);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyBoard_AbandonmentWithoutClosedRounds_ShowsCancellation(bool isLocalWinner)
    {
        Guid winner = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, FloorsBuilt = 12, FinalPosition = 1 } }
        }, isLocalWinner ? winner : null);

        Assert.Equal("Match.Results.Cancelled", results.ResultTitle);
    }

    [Fact]
    public void ApplyBoard_AbandonmentWithoutClosedRounds_LeavesUnsetFinalTower()
    {
        Guid winner = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, FloorsBuilt = 12, FinalPosition = 1 } }
        }, winner);

        Assert.Null(results.FinalTower);
    }

    [Fact]
    public void ApplyBoard_AbandonmentWithoutClosedRounds_HasOneFinalStandings()
    {
        Guid winner = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, FloorsBuilt = 12, FinalPosition = 1 } }
        }, winner);
        var survivor = Assert.Single(results.FinalStandings);
    }

    [Fact]
    public void ApplyBoard_AbandonmentWithoutClosedRounds_MatchesTotalFloors()
    {
        Guid winner = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, FloorsBuilt = 12, FinalPosition = 1 } }
        }, winner);
        var survivor = results.FinalStandings[0];

        Assert.Equal(0, survivor.TotalFloors);
    }

    [Fact]
    public void ApplyBoard_AbandonmentWithoutClosedRounds_LeavesUnsetPosition()
    {
        Guid winner = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, FloorsBuilt = 12, FinalPosition = 1 } }
        }, winner);
        var survivor = results.FinalStandings[0];

        Assert.Null(survivor.Position);
    }

    [Fact]
    public void ApplyBoard_AbandonmentWithoutClosedRounds_RejectsIsWinner()
    {
        Guid winner = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, FloorsBuilt = 12, FinalPosition = 1 } }
        }, winner);
        var survivor = results.FinalStandings[0];

        Assert.False(survivor.IsWinner);
    }

    [Fact]
    public void ApplyBoard_AbandonmentWithoutClosedRounds_ConfirmsIsLocal()
    {
        Guid winner = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyBoard(new MatchObservation
        {
            EndReason = MatchEndReason.Abandonment,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, FloorsBuilt = 12, FinalPosition = 1 } }
        }, winner);
        var survivor = results.FinalStandings[0];

        Assert.True(survivor.IsLocal);
    }

    [Theory]
    [InlineData(6, 5, true)]
    [InlineData(6, 6, true)]
    [InlineData(5, 6, false)]
    public void SetRoundReward_UniqueOrSharedLead_MatchesShowRoundReward(int ownHeight, int peerHeight, bool awarded)
    {
        var text = new Vertigo.Client.UI.Utilities.Localization.Services.TextLocalizer();
        MatchResultsViewModel results = new(text);
        Guid player = Guid.NewGuid();
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds =
            [
                new MatchRoundSummary
                {
                    RoundNumber = 1,
                    IsClosedWithoutMoves = true,
                    Players =
                    [
                        new() { PlayerId = player, FloorsBuilt = ownHeight, TotalFloors = 1 },
                        new() { PlayerId = Guid.NewGuid(), FloorsBuilt = peerHeight, TotalFloors = 100 }
                    ]
                }
            ]
        }, player);

        results.SetRoundReward(2, eligible: true);

        Assert.Equal(awarded, results.IsRoundRewardVisible);
    }

    [Theory]
    [InlineData(6, 5)]
    [InlineData(6, 6)]
    [InlineData(5, 6)]
    public void SetRoundReward_UniqueOrSharedLead_ConfirmsShowGlobalClosure(int ownHeight, int peerHeight)
    {
        var text = new Vertigo.Client.UI.Utilities.Localization.Services.TextLocalizer();
        MatchResultsViewModel results = new(text);
        Guid player = Guid.NewGuid();
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds =
            [
                new MatchRoundSummary
                {
                    RoundNumber = 1,
                    IsClosedWithoutMoves = true,
                    Players =
                    [
                        new() { PlayerId = player, FloorsBuilt = ownHeight, TotalFloors = 1 },
                        new() { PlayerId = Guid.NewGuid(), FloorsBuilt = peerHeight, TotalFloors = 100 }
                    ]
                }
            ]
        }, player);

        results.SetRoundReward(2, eligible: true);

        Assert.True(results.IsGlobalClosureVisible);
    }

    [Theory]
    [InlineData(6, 5)]
    [InlineData(6, 6)]
    [InlineData(5, 6)]
    public void SetRoundReward_UniqueOrSharedLead_RejectsShowRoundReward(int ownHeight, int peerHeight)
    {
        var text = new Vertigo.Client.UI.Utilities.Localization.Services.TextLocalizer();
        MatchResultsViewModel results = new(text);
        Guid player = Guid.NewGuid();
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds =
            [
                new MatchRoundSummary
                {
                    RoundNumber = 1,
                    IsClosedWithoutMoves = true,
                    Players =
                    [
                        new() { PlayerId = player, FloorsBuilt = ownHeight, TotalFloors = 1 },
                        new() { PlayerId = Guid.NewGuid(), FloorsBuilt = peerHeight, TotalFloors = 100 }
                    ]
                }
            ]
        }, player);

        results.SetRoundReward(2, eligible: true);
        results.SetRoundReward(2, eligible: false);

        Assert.False(results.IsRoundRewardVisible);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void ApplyGroups_LowerTowerClosesRound_HighlightsTallestTower(bool inspectCloser, bool expectedLeader)
    {
        Guid closer = Guid.NewGuid();
        Guid higher = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        results.ApplyGroups(new MatchSyncUpdate
        {
            Players = [
                new() { PlayerId = closer, Username = "Ana" },
                new() { PlayerId = higher, Username = "Beto" }
            ]
        }, closer);

        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 1,
                ClosedByPlayerId = closer,
                Players =
                [
                    new() { PlayerId = closer, PlayerUsername = "Ana", FloorsBuilt = 15, BonusFloors = 10,
                        TotalFloors = 25 },
                    new() { PlayerId = higher, PlayerUsername = "Beto", FloorsBuilt = 25, TotalFloors = 25 }
                ]
            }]
        }, closer);
        MatchRoundStandingRow score = results.RoundStandings.Single(row => row.IsLocal == inspectCloser);

        Assert.Equal(expectedLeader, score.IsRoundLeader);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_HasOneRoundStandings()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        MatchRoundStandingRow own = Assert.Single(results.RoundStandings, row => row.IsLocal);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_HasOneResultsRoundStandings()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        _ = results.RoundStandings.First(row => row.IsLocal);
        MatchRoundStandingRow peer = Assert.Single(results.RoundStandings, row => !row.IsLocal);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_ConfirmsShowRoundCloser()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        _ = results.RoundStandings.First(row => row.IsLocal);
        _ = results.RoundStandings.First(row => !row.IsLocal);

        Assert.True(results.IsRoundCloserVisible);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_PeerReportsOutcome()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        _ = results.RoundStandings.First(row => row.IsLocal);
        _ = results.RoundStandings.First(row => !row.IsLocal);

        Assert.Contains("Ana", results.RoundCloserText);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_ConfirmsIsRoundLeader()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        MatchRoundStandingRow own = results.RoundStandings.First(row => row.IsLocal);
        _ = results.RoundStandings.First(row => !row.IsLocal);

        Assert.True(own.IsRoundLeader);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_RejectsIsRoundLeader()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        _ = results.RoundStandings.First(row => row.IsLocal);
        MatchRoundStandingRow peer = results.RoundStandings.First(row => !row.IsLocal);

        Assert.False(peer.IsRoundLeader);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_MatchesFloorsBuilt()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        MatchRoundStandingRow own = results.RoundStandings.First(row => row.IsLocal);
        _ = results.RoundStandings.First(row => !row.IsLocal);

        Assert.Equal(5, own.FloorsBuilt);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_MatchesBonusFloors()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        MatchRoundStandingRow own = results.RoundStandings.First(row => row.IsLocal);
        _ = results.RoundStandings.First(row => !row.IsLocal);

        Assert.Equal(10, own.BonusFloors);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_MatchesTotalFloors()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        MatchRoundStandingRow own = results.RoundStandings.First(row => row.IsLocal);
        _ = results.RoundStandings.First(row => !row.IsLocal);

        Assert.Equal(35, own.TotalFloors);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_MatchesTowerHeight()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        MatchRoundStandingRow own = results.RoundStandings.First(row => row.IsLocal);
        MatchRoundStandingRow peer = results.RoundStandings.First(row => !row.IsLocal);

        Assert.Equal(own.TowerHeight * 2 / 5, peer.TowerHeight, precision: 4);
    }

    [Fact]
    public void ApplyGroups_RoundStanding_SeparatesTowerBrush()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer[] players =
        [
            new() { PlayerId = local, Username = "Ana", AvatarId = 1 },
            new() { PlayerId = other, Username = "Beto", AvatarId = 2 }
        ];
        results.ApplyGroups(new MatchSyncUpdate { Players = [.. players] }, local);
        results.ApplyGroups(new MatchSyncUpdate
        {
            Rounds = [new MatchRoundSummary
            {
                RoundNumber = 2,
                ClosedByPlayerId = local,
                Players =
                [
                    new() { PlayerId = local, PlayerUsername = "Ana", FloorsBuilt = 5, BonusFloors = 10,
                        TotalFloors = 35 },
                    new() { PlayerId = other, PlayerUsername = "Beto", FloorsBuilt = 2, TotalFloors = 40 }
                ]
            }]
        }, local);

        MatchRoundStandingRow own = results.RoundStandings.First(row => row.IsLocal);
        MatchRoundStandingRow peer = results.RoundStandings.First(row => !row.IsLocal);

        Assert.NotSame(own.TowerBrush, peer.TowerBrush);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_MatchesResultTitle()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);

        Assert.Equal("Match.Results.Defeat", results.ResultTitle);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_HasOneFinalStandings()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);
        MatchFinalStandingRow winner = Assert.Single(results.FinalStandings, row => row.IsWinner);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_HasOneResultsFinalStandings()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);
        _ = results.FinalStandings.First(row => row.IsWinner);
        MatchFinalStandingRow own = Assert.Single(results.FinalStandings, row => row.IsLocal);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_MatchesPosition()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);
        MatchFinalStandingRow winner = results.FinalStandings.First(row => row.IsWinner);
        _ = results.FinalStandings.First(row => row.IsLocal);

        Assert.Equal(1, winner.Position);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_MatchesTotalFloors()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);
        MatchFinalStandingRow winner = results.FinalStandings.First(row => row.IsWinner);
        _ = results.FinalStandings.First(row => row.IsLocal);

        Assert.Equal(31, winner.TotalFloors);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_MatchesOwnPosition()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);
        _ = results.FinalStandings.First(row => row.IsWinner);
        MatchFinalStandingRow own = results.FinalStandings.First(row => row.IsLocal);

        Assert.Equal(2, own.Position);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_MatchesOwnTotalFloors()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);
        _ = results.FinalStandings.First(row => row.IsWinner);
        MatchFinalStandingRow own = results.FinalStandings.First(row => row.IsLocal);

        Assert.Equal(12, own.TotalFloors);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_LeavesUnsetBuiltFloors()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);
        MatchFinalStandingRow winner = results.FinalStandings.First(row => row.IsWinner);
        _ = results.FinalStandings.First(row => row.IsLocal);

        Assert.Null(winner.BuiltFloors);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_MatchesTowerHeight()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);
        _ = results.FinalStandings.First(row => row.IsWinner);
        MatchFinalStandingRow own = results.FinalStandings.First(row => row.IsLocal);

        Assert.Equal(0, own.TowerHeight);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_ReusesTowerBrush()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);
        _ = results.FinalStandings.First(row => row.IsWinner);
        MatchFinalStandingRow own = results.FinalStandings.First(row => row.IsLocal);

        results.ApplyGroups(new MatchSyncUpdate { Players = [otherPlayer, localPlayer] }, local);

        Assert.Same(own.TowerBrush, results.FinalStandings.First(row => row.IsLocal).TowerBrush);
    }

    [Fact]
    public void ApplyGroups_FinalTurnWithoutPlayerGroup_HasOneFinalStandingsFinalStandings()
    {
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        MatchResultsViewModel results = new(new ResultsText());
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana", FinalPosition = 2,
            GlobalFloors = 12 };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto", FinalPosition = 1,
            GlobalFloors = 31 };
        results.ApplyGroups(new MatchSyncUpdate { Players = [localPlayer, otherPlayer] }, local);

        results.ApplyGroups(new MatchSyncUpdate
        {
            BaseRevision = 5,
            Turn = new MatchTurn { EndReason = MatchEndReason.Completed, WinnerIds = [other] }
        }, local);
        _ = results.FinalStandings.First(row => row.IsWinner);
        _ = results.FinalStandings.First(row => row.IsLocal);

        results.ApplyGroups(new MatchSyncUpdate { Players = [otherPlayer, localPlayer] }, local);

        Assert.Single(results.FinalStandings, row => row.IsLocal);
    }

    [Theory]
    [InlineData(0, 600, 0)]
    [InlineData(1, 600, 8)]
    [InlineData(600, 600, 108)]
    public void TowerHeight_DifferentTowerSizes_UsesBoundedRelativeDrawing(int floors, int tallest, double expected)
    {
        Assert.Equal(expected, MatchTowerResult.GetRelativeHeight(floors, tallest));
    }

    private static MatchRoundSummary CreateRound(int number, (int Built, int Bonus) floors, int total)
    {
        return new MatchRoundSummary
        {
            RoundNumber = number,
            Players =
            {
                new MatchRoundPlayerScore
                {
                    PlayerUsername = "Ana",
                    FloorsBuilt = floors.Built,
                    BonusFloors = floors.Bonus,
                    TotalFloors = total
                }
            }
        };
    }

    private sealed class ResultsText : ITextLocalizer
    {
        public string Get(string key)
        {
            return key switch
            {
                "Match.Results.RoundClosed" => "Ronda {0} finalizada",
                "Match.RoundStart.Number" => "Ronda {0} de {1}",
                "Match.RoundStart.Final" => "Ronda final",
                "Match.Results.RoundOption" => "Ronda {0}",
                "Match.Results.Winner" => "Ganó {0}",
                "Match.Results.HandClosed" => "{0} cerró la ronda.",
                "Match.Results.Winners" => "Ganaron {0}",
                _ => key
            };
        }
    }
}

using System.Globalization;
using System.Runtime.Serialization;
using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.Utilities.Sessions.Services;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchViewModelTests
{
    [Theory]
    [InlineData("es-MX", "Has perdido la conexión.", "Reintentar ahora")]
    [InlineData("en-US", "You have lost your connection.", "Retry now")]
    public void ObserveLocalConnectivity_RecoveryChanges_UsesLocalizedStatus(
        string cultureName, string title, string retryText)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            MatchViewModel model = new(new TextLocalizer());
            model.ApplyBoardFailure(
                new EndpointNotFoundException("Laboratory server unavailable."),
                1,
                isBoardRead: true);

            Assert.False(model.ObserveLocalConnectivity(true));
            Assert.Equal(title, model.ConnectionTitle);
            Assert.Equal(retryText, model.ReconnectText);
            Assert.True(model.ObserveLocalConnectivity(false));
            Assert.False(model.ObserveLocalConnectivity(false));
            Assert.True(model.NeedsReconnect);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void ObserveLocalConnectivity_AuthoritativeSuspension_PreservesInfrastructureNotice()
    {
        MatchViewModel model = CreateModel();
        model.ApplyBoardFailure(new EndpointNotFoundException("Laboratory server unavailable."), 1, isBoardRead: true);
        model.ObserveLocalConnectivity(true);

        model.ObserveInfrastructureTransition(new MatchBoardChanged
        {
            LobbyCode = "ABC234",
            PlayerUsername = string.Empty,
            Revision = 2,
            ActionKind = MatchBoardActionKind.IsInfrastructureSuspended
        });

        Assert.Equal("Match.Connection.Infrastructure.Title", model.ConnectionTitle);
        Assert.False(model.ObserveLocalConnectivity(false));
        Assert.True(model.NeedsReconnect);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ApplyBoardFailure_DependencyUnavailable_WaitsForAuthoritativeSuspension(bool readingBoard)
    {
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("es-MX");
            MatchViewModel model = new(new TextLocalizer());
            FaultException<ServiceFault> fault = new(new ServiceFault
            {
                ErrorCode = ServiceErrorCodes.DependencyUnavailable,
                MessageKey = ServiceMessageKeys.DependencyUnavailable
            });

            model.ApplyBoardFailure(fault, 1, readingBoard);
            Assert.True(model.NeedsReconnect);
            Assert.Equal("Conexión interrumpida", model.ConnectionTitle);

            model.ObserveInfrastructureTransition(new MatchBoardChanged
            {
                LobbyCode = "ABC234",
                PlayerUsername = string.Empty,
                Revision = 2,
                ActionKind = MatchBoardActionKind.IsInfrastructureSuspended
            });

            Assert.True(model.NeedsReconnect);
            Assert.Equal("Partida temporalmente suspendida", model.ConnectionTitle);
            Assert.Equal("Intentando restablecer el servicio...", model.ConnectionStatus);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void ApplyBoardFailure_ActionTimeout_StartsReadRecovery()
    {
        MatchViewModel model = CreateModel();

        model.ApplyBoardFailure(new TimeoutException(), 1, isBoardRead: false);

        Assert.True(model.NeedsReconnect);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    public void IsRetryableBoardFailure_Timeout_RequiresReadWithNewerNotification(
        bool isBoardRead, bool newerNotification, bool retryable)
    {
        Assert.Equal(retryable,
            MatchViewModel.IsRetryableBoardFailure(new TimeoutException(), isBoardRead, newerNotification));
    }

    [Theory]
    [InlineData(ServiceErrorCodes.Unexpected, true, true)]
    [InlineData(ServiceErrorCodes.Unexpected, false, false)]
    [InlineData(ServiceErrorCodes.Unauthorized, true, false)]
    public void IsRetryableBoardFailure_ServiceFault_RetriesOnlyUnexpectedReadFault(
        string errorCode, bool isBoardRead, bool retryable)
    {
        FaultException<ServiceFault> fault = new(new ServiceFault { ErrorCode = errorCode });
        Assert.Equal(retryable, MatchViewModel.IsRetryableBoardFailure(fault, isBoardRead, false));
    }

    [Theory]
    [InlineData("es-MX", "Plano Maestro")]
    [InlineData("en-US", "Master Plan")]
    public void MasterPlanTitle_ConfiguredCulture_UsesLocalizedResources(string cultureName, string expected)
    {
        CultureInfo previousCulture = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(cultureName);
            MatchViewModel model = new(new TextLocalizer());

            Assert.Equal(expected, model.MasterPlanTitle);
        }
        finally
        {
            CultureInfo.CurrentUICulture = previousCulture;
        }
    }

    [Fact]
    public void RefreshLocalization_MatchPanel_NotifiesItsLabels()
    {
        MatchViewModel model = CreateModel();
        List<string?> changes = [];
        model.PropertyChanged += (_, args) => changes.Add(args.PropertyName);

        model.RefreshLocalization();

        Assert.Contains(nameof(MatchViewModel.ChatText), changes);
        Assert.Contains(nameof(MatchViewModel.RecentMovesText), changes);
        Assert.Contains(nameof(MatchViewModel.MasterPlanTitle), changes);
    }

    [Fact]
    public void Activate_ValidMatch_ConfirmsActivated()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();

        bool activated = model.Activate(matchId, "ABC234");

        Assert.True(activated);
    }

    [Fact]
    public void Activate_ValidMatch_MatchesMatchId()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();

        bool activated = model.Activate(matchId, "ABC234");

        Assert.Equal(matchId, model.MatchId);
    }

    [Fact]
    public void Activate_ValidMatch_MatchesLobbyCode()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();

        bool activated = model.Activate(matchId, "ABC234");

        Assert.Equal("ABC234", model.LobbyCode);
    }

    [Fact]
    public void Activate_SameMatch_RejectsActivated()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.DraftMessage = "Mensaje sin enviar";

        bool activated = model.Activate(matchId, "abc234");

        Assert.False(activated);
    }

    [Fact]
    public void Activate_SameMatch_MatchesDraftMessage()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.DraftMessage = "Mensaje sin enviar";

        bool activated = model.Activate(matchId, "abc234");

        Assert.Equal("Mensaje sin enviar", model.DraftMessage);
    }

    [Fact]
    public void ApplyChatMessage_OutsideCurrentMatch_IgnoresMessages()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", Text = "Solo sala" });
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "ABC234", MatchId = Guid.NewGuid(), Text = "Otra partida"
        });
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "XYZ789", MatchId = matchId });
        DateTime sentAt = new(2026, 1, 15, 23, 7, 0, DateTimeKind.Utc);
        model.ApplyChatMessage(new LobbyChatMessage
        {
            LobbyCode = "abc234", MatchId = matchId, Text = "¡Vamos!", SenderUsername = "Ana", SentAt = sentAt
        });

        MatchChatRow message = Assert.Single(model.ChatMessages);
        Assert.Equal("¡Vamos!", message.Text);
        Assert.Equal("Ana", message.Sender);
        Assert.Equal(sentAt, message.SentAt);
        Assert.Equal(DateTimeKind.Utc, message.SentAt.Kind);
        Assert.Equal(sentAt.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture), message.LocalTimeText);
    }

    [Theory]
    [InlineData(-360, "17:07")]
    [InlineData(120, "01:07")]
    [InlineData(330, "04:37")]
    public void FormatTime_ServerTimestamp_ShowsTimeInPlayersZone(int offsetMinutes, string expected)
    {
        const string ZoneName = "Test zone";
        TimeZoneInfo zone = TimeZoneInfo.CreateCustomTimeZone(
            ZoneName,
            TimeSpan.FromMinutes(offsetMinutes),
            ZoneName,
            ZoneName);
        DateTime utc = new(2026, 1, 15, 23, 7, 0, DateTimeKind.Utc);

        Assert.Equal(expected, MatchChatRow.FormatTime(utc, zone));
        Assert.Equal(expected, MatchChatRow.FormatTime(DateTime.SpecifyKind(utc, DateTimeKind.Unspecified), zone));
    }

    [Fact]
    public void LocalTimeText_MissingTimestamp_IsEmpty()
    {
        MatchChatRow message = new() { Sender = "Ana", Text = "¡Vamos!" };

        Assert.Empty(message.LocalTimeText);
    }

    [Fact]
    public void ApplyChatNotification_QueuedBeforeAccountChange_IgnoresOldMessage()
    {
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(Sessions.PlayerSessionTests.CreateSession("old"));
        long original = TestValue.Require(session.Generation);
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        LobbyChatMessage message = new() { LobbyCode = "ABC234", MatchId = matchId, Text = "fixture" };
        Action applyQueued = () => model.ApplyChatNotification(original, message);

        session.SetSession(Sessions.PlayerSessionTests.CreateSession("new"));
        applyQueued();
        Assert.Empty(model.ChatMessages);
        model.ApplyChatNotification(session.Generation, message);

        Assert.Single(model.ChatMessages);
    }

    [Fact]
    public void ApplyChatMessage_HistoryAtCapacity_DropsOnlyOldestMessage()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");

        for (int index = 0; index <= 100; index++)
        {
            model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", MatchId = matchId,
                Text = $"#{index}" });
        }

        Assert.Equal(100, model.ChatMessages.Count);
        Assert.Equal("#1", model.ChatMessages[0].Text);
        Assert.Equal("#100", model.ChatMessages[^1].Text);
    }

    [Fact]
    public void Activate_AnotherMatch_ClearsChatHistory()
    {
        MatchViewModel model = CreateModel();
        Guid firstMatch = Guid.NewGuid();
        model.Activate(firstMatch, "ABC234");
        model.ApplyChatMessage(new LobbyChatMessage { LobbyCode = "ABC234", MatchId = firstMatch, Text = "Hola" });
        model.Activate(Guid.NewGuid(), "ABC234");

        Assert.Empty(model.ChatMessages);
    }

    [Fact]
    public void Activate_EmptyMatchId_RejectsActivated()
    {
        MatchViewModel model = CreateModel();

        bool activated = model.Activate(Guid.Empty, "ABC234");

        Assert.False(activated);
    }

    [Fact]
    public void Activate_EmptyMatchId_MatchesMatchIdEmpty()
    {
        MatchViewModel model = CreateModel();

        bool activated = model.Activate(Guid.Empty, "ABC234");

        Assert.Equal(Guid.Empty, model.MatchId);
    }

    [Fact]
    public void Reset_ActiveMatch_MatchesMatchIdEmpty()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = "Hola";

        model.Reset();

        Assert.Equal(Guid.Empty, model.MatchId);
    }

    [Fact]
    public void Reset_ActiveMatch_LeavesLobbyCodeEmpty()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = "Hola";

        model.Reset();

        Assert.Empty(model.LobbyCode);
    }

    [Fact]
    public void Reset_ActiveMatch_LeavesDraftMessageEmpty()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = "Hola";

        model.Reset();

        Assert.Empty(model.DraftMessage);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_PlayerSelection_FollowsPlayerIdWhenRowsChange(bool targetStillPresent)
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid targetId = Guid.NewGuid();
        MatchBoardPlayer otherPlayer = new() { PlayerId = Guid.NewGuid(), Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 1,
            Players = [new MatchBoardPlayer { PlayerId = targetId, Username = "Luis" }, otherPlayer]
        });
        model.SelectedPlayer = model.Players[0];

        MatchObservation updated = new()
        {
            MatchId = matchId,
            Revision = 2,
            Players = [otherPlayer]
        };
        if (targetStillPresent)
        {
            updated.Players.Add(new MatchBoardPlayer { PlayerId = targetId, Username = "Luis", FloorsBuilt = 2 });
        }

        Assert.True(model.ApplyBoard(updated));
        if (targetStillPresent)
        {
            Assert.Same(model.Players[1], model.SelectedPlayer);
            Assert.Equal(2, model.SelectedPlayer.FloorsBuilt);
        }
        else
        {
            Assert.Null(model.SelectedPlayer);
        }

        model.Activate(Guid.NewGuid(), "DEF234");
        Assert.Null(model.SelectedPlayer);
    }

    [Fact]
    public void ApplyBoard_ClosedRound_ExposesSummaryAndIgnoresOlderResponses()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchRoundSummary summary = new() { RoundNumber = 1 };

        bool accepted = model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 20,
            RoundNumber = 2,
            RoundSummaries = new List<MatchRoundSummary> { summary }
        });
        bool stale = model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 19, RoundNumber = 1 });

        Assert.True(accepted);
        Assert.False(stale);
        Assert.Equal(1, Assert.Single(model.RoundSummaries).RoundNumber);
        model.Reset();
        Assert.Empty(model.RoundSummaries);
    }

    [Fact]
    public void GetMatchUpdate_SerializedResponse_DistinguishesEmptyFromAbsentGroups()
    {
        DataContractSerializer serializer = new(typeof(MatchSyncUpdate));
        using MemoryStream stream = new();
        serializer.WriteObject(stream, new MatchSyncUpdate
        {
            Rounds = [],
            Presence = new MatchPresence()
        });
        stream.Position = 0;

        MatchSyncUpdate update = Assert.IsType<MatchSyncUpdate>(serializer.ReadObject(stream));

        Assert.Empty(TestValue.Require(update.Rounds));
        Assert.Null(update.RecentMoves);
        Assert.Empty(TestValue.Require(update.Presence).Expelled);
        Assert.Empty(TestValue.Require(update.Presence).ExpelledByVote);
        Assert.Null(update.Voting);
    }

    [Fact]
    public void ApplyBoard_WithRecentMoves_ShowsMostRecentLast()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId,
            Revision = 5,
            RecentMoves =
            {
                new MatchBoardMove { PlayerUsername = "Ana", PilePosition = 1, PreviousTop = 12, CardNumbers = { 15 } },
                new MatchBoardMove { PlayerUsername = "Beto", PilePosition = 2,
                    ActionKind = MatchBoardActionKind.Dismantle },
                new MatchBoardMove { PlayerUsername = "Ana", PilePosition = 3, PreviousTop = 20,
                    ActionKind = MatchBoardActionKind.MasterPlan, CardNumbers = { 24, 30 } }
            }
        };

        Assert.True(model.ApplyBoard(board));
        Assert.False(model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 }));

        string[] expected = { "Ana jugó 12 → 15 · torre 1",
            "Beto desmontó la torre 2.", "Ana usó un Plano Maestro: 20 → 24 → 30 · torre 3" };
        Assert.Equal(expected, model.RecentMoves.Select(move => move.Text));
        model.Reset();
        Assert.Empty(model.RecentMoves);
    }

    [Theory]
    [InlineData("es", "Rafa abandonó la partida.", "Expulsaron a Rafa por votación.")]
    [InlineData("en", "Rafa left the match.", "Rafa was expelled by vote.")]
    public void ApplyBoard_DepartureAndExpulsion_ShowsDistinctLocalizedHistory(
        string culture, string departure, string expulsion)
    {
        CultureInfo previous = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            MatchViewModel model = new(new TextLocalizer());
            Guid matchId = Guid.NewGuid();
            model.Activate(matchId, "ABC234");
            MatchObservation board = new()
            {
                MatchId = matchId,
                Revision = 2,
                RecentMoves =
                [
                    new() { Revision = 1, ActionKind = MatchBoardActionKind.LeftMatch, PlayerUsername = "Rafa" },
                    new() { Revision = 2, ActionKind = MatchBoardActionKind.ExpelledByVote, PlayerUsername = "Rafa" }
                ]
            };

            bool applied = model.ApplyBoard(board);

            Assert.True(applied);
            Assert.Equal(new[] { departure, expulsion }, model.RecentMoves.Select(move => move.Text));
        }
        finally
        {
            CultureInfo.CurrentUICulture = previous;
        }
    }

    [Fact]
    public void ApplyBoard_RecentMoves_NotifiesObserversOnlyForNewMoves()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        int changes = 0;
        model.RecentMoves.CollectionChanged += (_, _) => changes++;
        ApplyMove(revision: 5, moveRevision: 5);
        Assert.True(changes > 0);

        changes = 0;
        ApplyMove(revision: 6, moveRevision: 5);
        Assert.Equal(0, changes);

        ApplyMove(revision: 7, moveRevision: 7);
        Assert.True(changes > 0);
        Assert.Equal(7, Assert.Single(model.RecentMoves).Revision);

        void ApplyMove(long revision, long moveRevision)
        {
            Assert.True(model.ApplyBoard(new MatchObservation
            {
                MatchId = matchId,
                Revision = revision,
                RecentMoves = [new MatchBoardMove
                {
                    Revision = moveRevision,
                    PlayerUsername = "Ana",
                    ActionKind = MatchBoardActionKind.Dismantle,
                    PilePosition = 1
                }]
            }));
        }
    }

    [Fact]
    public void ApplyBoard_FinalResult_PersistsUntilAnotherMatchIsActivated()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid winner = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation final = new()
        {
            MatchId = matchId,
            Revision = 30,
            EndReason = MatchEndReason.Completed,
            WinnerIds = { winner },
            Players = { new MatchBoardPlayer { PlayerId = winner, Username = "Ana" } },
            RoundSummaries = { new MatchRoundSummary { RoundNumber = 3 } }
        };

        Assert.True(model.ApplyBoard(final));
        Assert.False(model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 29 }));
        Assert.True(model.Results.HasFinalResult);
        Assert.True(model.Results.IsExpanded);

        model.Activate(Guid.NewGuid(), "XYZ789");

        Assert.False(model.Results.HasResults);
        Assert.False(model.Results.IsExpanded);
        Assert.Empty(model.RoundSummaries);
    }

    [Fact]
    public void ApplyBoard_FinalResult_OffersReturnToMenuInsteadOfAbandonment()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        Assert.Equal("Match.ExitConfirmTitle", model.ExitConfirmTitleText);

        Assert.True(model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 10,
            EndReason = MatchEndReason.Completed
        }));

        Assert.Equal("Match.Exit.ReturnHome", model.ExitText);
        Assert.Equal("Match.Exit.FinalBody", model.ExitConfirmBodyText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_OngoingMatch_OffersReturnToMenuOnlyToExpelledPlayer(bool localWasExpelled)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation { MatchId = matchId, Revision = 4 });
        Assert.Equal("Match.Exit", model.ExitText);
        List<string?> changed = new();
        model.PropertyChanged += (_, args) => changed.Add(args.PropertyName);

        Assert.True(model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId,
            Revision = 5,
            ExpelledPlayerIds = { localWasExpelled ? local : other }
        }));

        Assert.Equal(localWasExpelled ? "Match.Exit.ReturnHome" : "Match.Exit", model.ExitText);
        Assert.Equal(localWasExpelled ? "Match.Exit.ReturnHome" : "Match.ExitConfirmTitle", model.ExitConfirmTitleText);
        Assert.Equal(localWasExpelled ? "Match.Exit.FinalBody" : "Match.ExitConfirmBody", model.ExitConfirmBodyText);
        Assert.Contains(nameof(MatchViewModel.ExitText), changed);
        changed.Clear();
        model.Activate(Guid.NewGuid(), "XYZ789");
        Assert.Contains(nameof(MatchViewModel.ExitText), changed);
        Assert.Equal("Match.Exit", model.ExitText);
    }

    [Fact]
    public void RequestExit_ResolvedBoardContext_EnablesConfirmationWhenDialogOpens()
    {
        ServiceCollection services = new();
        services.AddVertigoClientNetworking();
        services.AddSingleton<ITextLocalizer>(new FakeTextLocalizer());
        services.AddSingleton<IClientErrorText, ClientErrorText>();
        services.AddSingleton<ISessionGuard, SessionGuard>();
        services.AddTransient<UiServices>();
        services.AddTransient<UiNavigationContext>();
        services.AddTransient<MatchBoardContext>();
        using ServiceProvider provider = services.BuildServiceProvider();
        MatchViewModel model = new(provider.GetRequiredService<MatchBoardContext>(),
            provider.GetRequiredService<IChatClient>());
        model.Activate(Guid.NewGuid(), "ABC234");
        Assert.False(model.ConfirmExitCommand.CanExecute(null));

        model.RequestExitCommand.Execute(null);

        Assert.True(model.IsExitConfirmationOpen);
        Assert.True(model.ConfirmExitCommand.CanExecute(null));
        Assert.Equal("Match.ExitConfirmTitle", model.ExitConfirmTitleText);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ApplyBoard_ExpulsionPrompt_ShowsTargetNoticeOrVotingControlsAndClosesOnExpulsion(bool isTarget)
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        Guid target = isTarget ? local : other;
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local,
            Username = "Ana",
            Token = "test-session",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = true
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");

        MatchObservation pending = new()
        {
            MatchId = matchId,
            Revision = 5,
            ExpulsionVotesRequired = 2,
            Players = [new() { PlayerId = local }, new() { PlayerId = other }, new() { PlayerId = Guid.NewGuid() }],
            ExpulsionVotes = [new() { BallotId = 5, TargetPlayerId = target, VoteCount = 1 }]
        };
        model.ApplyBoard(pending);
        MatchExpulsionPrompt prompt = Assert.Single(model.ExpulsionPrompts);
        Assert.Equal(isTarget ? "Match.Expulsion.TargetNotice" : "Match.Expulsion.Notice", prompt.Heading);
        Assert.Equal(!isTarget, prompt.CanRespond);

        if (!isTarget)
        {
            model.ApplyBoardAndHand(pending, new MatchPrivateHand
            {
                MatchId = matchId,
                PlayerId = local,
                Revision = 5,
                VotedExpulsionTargetIds = [target]
            });
            prompt = Assert.Single(model.ExpulsionPrompts);
            Assert.False(prompt.CanRespond);
            Assert.True(prompt.CanHide);
            prompt.HideCommand.Execute(null);
            Assert.Empty(model.ExpulsionPrompts);
            Assert.True(model.HasHiddenExpulsionPrompts);
            model.ShowExpulsionPromptsCommand.Execute(null);
            Assert.True(Assert.Single(model.ExpulsionPrompts).CanHide);
        }

        model.ApplyBoardAndHand(new MatchObservation
        {
            MatchId = matchId,
            Revision = 6,
            Players = pending.Players.Where(player => player.PlayerId != target).ToList(),
            ExpelledPlayerIds = [target],
            ExpelledByVotePlayerIds = [target],
            RecentMoves = [new() { ActionKind = MatchBoardActionKind.ExpelledByVote, PlayerUsername = "Rafa" }]
        }, null);

        Assert.Empty(model.ExpulsionPrompts);
        Assert.Equal(isTarget, model.WasExpelledByVote);
        Assert.Equal(isTarget ? "Match.Exit.ReturnHome" : "Match.Exit", model.ExitText);
        Assert.Equal("Expulsaron a Rafa por votación.", Assert.Single(model.RecentMoves).Text);
    }

    [Theory]
    [InlineData("  Si\u0301, vamos.  ")]
    [InlineData("hello\nworld")]
    [InlineData("    ")]
    public void DraftMessage_InputChanges_MatchesDraftMessage(string input)
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = input;

        Assert.Equal(input, model.DraftMessage);
    }

    [Theory]
    [InlineData("  Si\u0301, vamos.  ", "10/30")]
    [InlineData("hello\nworld", "11/30")]
    [InlineData("    ", "0/30")]
    public void DraftMessage_InputChanges_MatchesChatLengthLabel(string input, string count)
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = input;

        Assert.Equal(count, model.ChatLengthLabel);
    }

    [Theory]
    [InlineData("  Si\u0301, vamos.  ", "")]
    [InlineData("hello\nworld", "Chat.InvalidCharacters")]
    [InlineData("    ", "")]
    public void DraftMessage_InputChanges_MatchesChatStatus(string input, string status)
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = input;

        Assert.Equal(status, model.ChatStatus);
    }

    [Theory]
    [InlineData("  Si\u0301, vamos.  ", "")]
    [InlineData("hello\nworld", "Chat.InvalidCharacters")]
    [InlineData("    ", "")]
    public void DraftMessage_InputChanges_MatchesHasChatStatus(string input, string status)
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = input;

        Assert.Equal(status.Length > 0, model.HasChatStatus);
    }

    [Fact]
    public void ChatSuccess_AfterRejectedSend_NotifiesOnlyConsistentEmptyDraft()
    {
        MatchViewModel model = CreateModel();
        model.DraftMessage = "Una jugada";
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.TechnicalFailure(FailureKind.Timeout));
        Assert.Equal("Una jugada", model.DraftMessage);
        Assert.NotEmpty(model.ChatStatus);

        List<(string? Property, string Draft, string Counter, string Status, bool HasStatus)> changes = new();
        model.PropertyChanged += (_, args) => changes.Add((args.PropertyName, model.DraftMessage,
            model.ChatLengthLabel, model.ChatStatus, model.HasChatStatus));

        model.BeginChatSend();

        Assert.NotEmpty(changes);
        Assert.All(changes, state =>
        {
            Assert.Equal("Una jugada", state.Draft);
            Assert.Equal("10/30", state.Counter);
            Assert.Empty(state.Status);
            Assert.False(state.HasStatus);
        });

        changes.Clear();
        model.ApplyChatSendResult((0, 1), ClientResult<bool>.Success(true));

        Assert.Contains(changes, state => state.Property == nameof(MatchViewModel.DraftMessage));
        Assert.All(changes, state =>
        {
            Assert.Empty(state.Draft);
            Assert.Equal("0/30", state.Counter);
            Assert.Empty(state.Status);
            Assert.False(state.HasStatus);
        });
    }

    [Fact]
    public void OversizedDraft_MatchReset_ClearsEditor()
    {
        MatchViewModel model = CreateModel();
        model.Activate(Guid.NewGuid(), "ABC234");
        model.DraftMessage = new string('a', MatchChatRules.MaximumInputLength + 1);
        Assert.Equal("Chat.TooLong", model.ChatStatus);
        Assert.Equal(">30/30", model.ChatLengthLabel);

        model.Reset();

        Assert.Empty(model.ChatStatus);
        Assert.Equal("0/30", model.ChatLengthLabel);
    }

    [Fact]
    public void ApplyBoard_OtherPlayersTurnAndOwnRename_KeepsOwnIdentity()
    {
        Guid matchId = Guid.NewGuid();
        Guid local = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        PlayerSession session = new(TimeProvider.System);
        session.SetSession(new UserSession
        {
            PlayerId = local, Username = "Ana", Token = "test-token", ExpiresAt = DateTime.UtcNow.AddHours(1)
        });
        MatchViewModel model = new(new FakeTextLocalizer(), session, TimeProvider.System);
        model.Activate(matchId, "ABC234");
        MatchBoardPlayer localPlayer = new() { PlayerId = local, Username = "Ana" };
        MatchBoardPlayer otherPlayer = new() { PlayerId = other, Username = "Beto" };
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = local, Players = [localPlayer, otherPlayer]
        });
        Assert.True(TestValue.Require(model.OwnPlayer).IsCurrentTurn);

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = other,
            Players = [new() { PlayerId = local, Username = "AnaNueva" }, otherPlayer]
        });

        MatchPlayerRow own = Assert.Single(model.Players, row => row.IsMe);
        Assert.Equal("AnaNueva", own.Username);
        Assert.False(own.IsCurrentTurn);
        Assert.Equal(other, Assert.Single(model.Players, row => row.IsCurrentTurn).PlayerId);
    }

    [Fact]
    public void ApplyBoard_AuthoritativeExpulsion_KeepsKnownParticipantWithoutAction()
    {
        MatchViewModel model = CreateModel();
        Guid matchId = Guid.NewGuid();
        Guid host = Guid.NewGuid();
        Guid peer = Guid.NewGuid();
        MatchBoardPlayer active = new() { PlayerId = host, Username = "Ana" };
        model.Activate(matchId, "ABC234");
        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 3, CurrentTurnPlayerId = host,
            Players = [active, new() { PlayerId = peer, Username = "Beto" }]
        });

        model.ApplyBoard(new MatchObservation
        {
            MatchId = matchId, Revision = 4, CurrentTurnPlayerId = host, Players = [active],
            ExpelledPlayerIds = [peer], ExpelledByVotePlayerIds = [peer]
        });

        MatchPlayerRow expelled = Assert.Single(model.Players, row => row.IsUnavailable);
        Assert.Equal(peer, expelled.PlayerId);
        Assert.Equal("Match.Player.Expelled", expelled.StatusText);
        Assert.False(expelled.HasVoteButton);
        Assert.False(expelled.IsCurrentTurn);
    }

    [Fact]
    public void ApplyBoard_MasterPlanWithZeroUses_ShowsSpentOnlyAfterAnAuthorizedMove()
    {
        MatchViewModel model = CreateModel();
        Guid local = Guid.NewGuid();
        Guid matchId = Guid.NewGuid();
        model.Activate(matchId, "ABC234");
        MatchObservation board = new()
        {
            MatchId = matchId, Revision = 1, CurrentTurnPlayerId = local,
            Players = [new MatchBoardPlayer { PlayerId = local, Username = "Ana" }]
        };
        MatchPrivateHand hand = new() { MatchId = matchId, PlayerId = local };
        Assert.True(model.ApplyBoardAndHand(board, hand));
        Assert.Equal("Match.Action.Unavailable", model.MasterPlanStatusText);

        board.Revision = 2;
        board.RecentMoves = [new MatchBoardMove
        {
            Revision = 2, PlayerId = local, ActionKind = MatchBoardActionKind.MasterPlan,
            CardNumbers = [30, 32], PilePosition = 1
        }];
        Assert.True(model.ApplyBoardAndHand(board, hand));
        Assert.Equal("Match.Action.Spent", model.MasterPlanStatusText);
    }

    private static MatchViewModel CreateModel()
    {
        return new MatchViewModel(new FakeTextLocalizer());
    }

    private sealed class FakeTextLocalizer : ITextLocalizer
    {
        public string Get(string key)
        {
            return key switch
            {
                "Match.Move.Placement" => "{0} jugó {1} · torre {2}",
                "Match.Move.MasterPlan" => "{0} usó un Plano Maestro: {1} · torre {2}",
                "Match.Move.Dismantle" => "{0} desmontó la torre {1}.",
                "Match.Move.LeftMatch" => "{0} salió de la partida.",
                "Match.Move.ExpelledByVote" => "Expulsaron a {0} por votación.",
                _ => key
            };
        }
    }
}

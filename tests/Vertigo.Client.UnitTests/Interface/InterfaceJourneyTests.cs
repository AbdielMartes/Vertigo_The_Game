using System.Collections.Concurrent;
using System.ServiceModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;

using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Controls;
using Vertigo.Client.UI.Utilities.Audio;
using Vertigo.Client.UI.Utilities.Settings.Interfaces;
using Vertigo.Client.UI.Views;
using Vertigo.Client.UnitTests.Networking;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Testing;

using NavigationPage = Vertigo.Client.Core.Navigation.NavigationPage;

namespace Vertigo.Client.UnitTests.Interface;

[Collection(nameof(ClientNetTcpEnvironment))]
public sealed partial class InterfaceJourneyTests
{
    private const string RoomCode = "ABC234";
    private const string Username = "Builder";
    private const string Password = "Fixture1!";
    private static readonly TimeSpan MatchDeadline = TimeSpan.FromSeconds(10);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task MasterPlan_AddAcrossIncrementalUpdate_AddsExactlyOneModule(bool presence)
    {
        var result = await ReadAsync(async ui =>
        {
            MatchSyncUpdate full = await OpenPlanBoardAsync(ui, initialHand: ([15, 22], MatchAvailableActions.None));
            ui.Click(ui.Button(ui.Match.SelectMasterPlanCommand));
            ui.Match.SelectedPile = ui.Match.Piles.Single();
            AddPlanModule(ui, 15);
            ui.Click(ReadHandModule(ui, 22));
            Button add = ui.Button(ui.Match.AddMasterPlanModuleCommand);
            add.BringIntoView();
            ui.Layout();
            Point point = add.TranslatePoint(new Point(add.Bounds.Width / 2, add.Bounds.Height / 2), ui.Window)
                ?? throw new InvalidOperationException("The add button is outside the window.");
            ui.Window.MouseDown(point, MouseButton.Left);

            await (presence ? PublishPlanPresenceAsync(ui, full) : PublishPrivateVoteAsync(ui, full));
            var selection = (ui.Match.SelectedPile?.Position, ui.Match.SelectedCard?.CardNumber);
            ui.Window.MouseUp(point, MouseButton.Left);

            string draft = string.Join(',', ui.Match.MasterPlanSteps.Where(step => !step.IsTowerTop)
                .Select(step => step.Number));
            return (selection, draft);
        });

        Assert.Equal((((int?)1, (int?)22), "15,22"), result);
    }

    private static ListBoxItem ReadHandModule(InterfaceSession ui, int number)
    {
        return ui.Control<ListBox>("lstMatchHand").GetVisualDescendants().OfType<ListBoxItem>()
            .Single(item => item.DataContext is Vertigo.Client.UI.ViewModels.Presentation.MatchCardRow card
                && card.CardNumber == number);
    }

    public static TheoryData<bool, int, int> MasterPlanWindowSizes => new()
    {
        { false, 1, 2 },
        { false, 8, 6 },
        { true, 4, 4 },
        { true, 8, 6 }
    };

    [Theory]
    [MemberData(nameof(MasterPlanWindowSizes))]
    public async Task MasterPlan_LargeHandAndRoundNotice_KeepsAllPilesInTheBoard(
        bool compact, int piles, int players)
    {
        int visible = await ReadAsync(async ui =>
        {
            ui.Window.Width = compact ? 1024 : 1280;
            ui.Window.Height = compact ? 650 : 720;
            _ = await OpenPlanBoardAsync(ui, (piles, players),
                ([15, 22, 30, 40, 50, 60, 70, 80, 90, 95], MatchAvailableActions.None));
            if (!ui.Control<Border>("pnlRoundStart").IsVisible)
            {
                throw new InvalidOperationException("The round notice must be visible during the interaction.");
            }

            PreparePlan(ui);
            AddPlanModule(ui, 15);
            AddPlanModule(ui, 22);
            ui.Layout();

            return CountVisiblePiles(ui);
        });

        Assert.Equal(piles, visible);
    }

    [Fact]
    public async Task MasterPlan_ClicksValidAndInvalidModules_QueuesOnlyTheLegalChain()
    {
        int[] draft = await ReadAsync(async ui =>
        {
            _ = await OpenPlanBoardAsync(ui, initialHand: ([15, 22, 95], MatchAvailableActions.None));
            PreparePlan(ui);

            AddPlanModule(ui, 15);
            AddPlanModule(ui, 95);
            AddPlanModule(ui, 22);

            return ui.Match.Piles.Single().PlanModules.ToArray();
        });

        Assert.Equal(new[] { 15, 22 }, draft);
    }

    [Fact]
    public async Task MasterPlan_FocusingHandModule_DoesNotQueueIt()
    {
        int[] draft = await ReadAsync(async ui =>
        {
            _ = await OpenPlanBoardAsync(ui, initialHand: ([15, 22], MatchAvailableActions.None));
            PreparePlan(ui);
            ReadHandModule(ui, 15).Focus();

            ui.Window.KeyPress(Key.Space, RawInputModifiers.None, PhysicalKey.Space, " ");

            return ui.Match.Piles.Single().PlanModules.ToArray();
        });

        Assert.Empty(draft);
    }

    [Theory]
    [InlineData(false, 1)]
    [InlineData(true, 0)]
    public async Task MasterPlan_UndoOrCancel_UpdatesTheProvisionalTower(bool cancel, int remaining)
    {
        int count = await ReadAsync(async ui =>
        {
            _ = await OpenPlanBoardAsync(ui, initialHand: ([15, 22], MatchAvailableActions.None));
            PreparePlan(ui);
            AddPlanModule(ui, 15);
            AddPlanModule(ui, 22);

            ui.Click(ui.Button(cancel ? ui.Match.CancelMasterPlanCommand : ui.Match.RemoveMasterPlanModuleCommand));

            return ui.Match.Piles.Single().PlanModules.Count;
        });

        Assert.Equal(remaining, count);
    }

    [Fact]
    public async Task MasterPlan_ConfirmTwice_SubmitsExactlyOneCompleteRequest()
    {
        string[] requests = await ReadAsync(async ui =>
        {
            MatchSyncUpdate full = await OpenPlanBoardAsync(ui, initialHand: ([15, 22], MatchAvailableActions.None));
            ConcurrentQueue<string> submitted = new();
            using ManualResetEventSlim release = new();
            ui.LobbyClient.OnUseMasterPlan = request =>
            {
                string modules = string.Join(',', request.CardNumbers);
                submitted.Enqueue($"{request.ExpectedRevision}/{request.PilePosition}/{modules}");
                _ = release.Wait(MatchDeadline);
                return new MatchActionReceipt { MatchId = full.MatchId, Revision = 2 };
            };
            PreparePlan(ui);
            AddPlanModule(ui, 15);
            AddPlanModule(ui, 22);

            SubmitPlanTwice(ui, release);
            await (ui.Match.PlayMasterPlanCommand.ExecutionTask ?? Task.CompletedTask).WaitAsync(MatchDeadline);

            return submitted.ToArray();
        });

        Assert.Equal(new[] { "1/1/15,22" }, requests);
    }

    [Fact]
    public async Task MasterPlan_SelectingHandModule_DoesNotAddIt()
    {
        int[] draft = await ReadAsync(async ui =>
        {
            _ = await OpenPlanBoardAsync(ui, initialHand: ([15, 22], MatchAvailableActions.None));
            PreparePlan(ui);

            ui.Click(ReadHandModule(ui, 15));

            return ui.Match.Piles.Single().PlanModules.ToArray();
        });

        Assert.Empty(draft);
    }

    private static void AddPlanModule(InterfaceSession ui, int number)
    {
        ui.Click(ReadHandModule(ui, number));
        ui.Click(ui.Button(ui.Match.AddMasterPlanModuleCommand));
    }

    private static void SubmitPlanTwice(InterfaceSession ui, ManualResetEventSlim release)
    {
        Button confirm = ui.Button(ui.Match.PlayMasterPlanCommand);
        try
        {
            ui.Click(confirm);
            ui.Click(confirm);
        }
        finally
        {
            release.Set();
        }
    }

    private static void PreparePlan(InterfaceSession ui)
    {
        ui.Click(ui.Button(ui.Match.SelectMasterPlanCommand));
        ListBox piles = ui.Control<ListBox>("lstMatchPiles");
        ListBoxItem first = piles.GetVisualDescendants().OfType<ListBoxItem>().First();
        ui.Click(first);
    }

    private static int CountVisiblePiles(InterfaceSession ui)
    {
        ListBox board = ui.Control<ListBox>("lstMatchPiles");
        return board.GetVisualDescendants().OfType<ListBoxItem>().Count(item =>
            item.Bounds.Width > 0 && item.Bounds.Height > 0 && item.TranslatePoint(new Point(), board) is { } origin
            && origin.Y >= 0 && origin.Y + item.Bounds.Height <= board.Bounds.Height + 1);
    }

    private static async Task<MatchSyncUpdate> OpenPlanBoardAsync(InterfaceSession ui,
        (int Piles, int Players)? dimensions = null,
        (int[] Cards, MatchAvailableActions Actions)? initialHand = null)
    {
        UserSession local = ui.SignIn();
        MatchSyncUpdate full = MatchBoard(Guid.NewGuid(), local.PlayerId, dimensions?.Players ?? 6);
        MatchPrivateHand hand = TestValue.Require(full.Hand);
        hand.MasterPlans = 1;
        hand.Cards = initialHand?.Cards.ToList() ?? [15];
        if (initialHand is { Actions: not MatchAvailableActions.None } resources)
        {
            hand.RecyclesRemaining = 1;
            hand.IsInversionAvailable = true;
            hand.AvailableActions = resources.Actions;
        }
        TestValue.Require(full.Turn).TotalRounds = 3;
        TestValue.Require(full.Piles).AddRange(Enumerable.Range(2, (dimensions?.Piles ?? 1) - 1).Select(index =>
            new MatchBoardPile { Position = index, TopCardNumber = 30 + index, CardCount = 1 }));
        ui.LobbyClient.OnReadMatch = _ => full;
        ui.Match.Activate(full.MatchId, RoomCode);
        Task first = WaitForBoardReadAsync(ui);
        ui.Navigation.NavigateTo(NavigationPage.Match);
        await first;
        return full;
    }

    private static Task PublishPrivateVoteAsync(InterfaceSession ui, MatchSyncUpdate full)
    {
        MatchSyncCursor before = TestValue.Require(full.Cursor);
        MatchPrivateHand hand = TestValue.Require(full.Hand);
        var kind = MatchBoardActionKind.ExpulsionVoteRecorded;
        MatchSyncCursor cursor = MatchCursor((before.MatchId, before.PlayerId, before.Instance), 2, kind);
        cursor.Hand = 2;
        ui.LobbyClient.OnReadMatch = _ => new MatchSyncUpdate
        {
            BaseRevision = 1, Cursor = cursor, ServerTimeUtc = full.ServerTimeUtc,
            Voting = new MatchVoting { Revision = 2 },
            Hand = CopyPrivateHandAfterVote(hand)
        };
        Task refresh = WaitForBoardReadAsync(ui);
        ui.LobbyClient.NotifyMatchBoardChanged(new MatchBoardChanged
        {
            MatchId = before.MatchId, LobbyCode = RoomCode, Revision = 2, ActionKind = kind,
            PlayerUsername = string.Empty
        });
        return refresh;
    }

    private static Task PublishPlanPresenceAsync(InterfaceSession ui, MatchSyncUpdate full)
    {
        MatchSyncCursor before = TestValue.Require(full.Cursor);
        const MatchBoardActionKind kind = MatchBoardActionKind.PresenceConfirmed;
        ui.LobbyClient.OnReadMatch = _ => new MatchSyncUpdate
        {
            BaseRevision = before.Revision,
            Cursor = MatchCursor((before.MatchId, before.PlayerId, before.Instance), 2, kind),
            ServerTimeUtc = full.ServerTimeUtc, Presence = new MatchPresence()
        };
        Task read = WaitForBoardReadAsync(ui);
        ui.LobbyClient.NotifyMatchBoardChanged(new MatchBoardChanged
        {
            MatchId = before.MatchId, LobbyCode = RoomCode, Revision = 2, ActionKind = kind,
            PlayerUsername = string.Empty
        });
        return read;
    }

    private static MatchPrivateHand CopyPrivateHandAfterVote(MatchPrivateHand hand)
    {
        return new MatchPrivateHand
        {
            MatchId = hand.MatchId, PlayerId = hand.PlayerId, Revision = 2, VotingRevision = 2,
            Cards = [.. hand.Cards], MasterPlans = hand.MasterPlans, RecyclesRemaining = hand.RecyclesRemaining,
            IsInversionAvailable = hand.IsInversionAvailable, AvailableActions = hand.AvailableActions
        };
    }

    [Theory]
    [InlineData(MatchBoardActionKind.Dismantle, 95)]
    [InlineData(MatchBoardActionKind.Recycled, 95)]
    [InlineData(MatchBoardActionKind.StructuralInversion, 10)]
    public async Task TowerAction_VoteBetweenPointerPressAndRelease_SubmitsTheCurrentRevision(
        MatchBoardActionKind action, int card)
    {
        long[] revisions = await ReadAsync(ui => SendTowerActionAcrossVote(ui, action, card));

        Assert.Equal(new long[] { 2 }, revisions);
    }

    private static async Task<long[]> SendTowerActionAcrossVote(InterfaceSession ui, MatchBoardActionKind action,
        int card)
    {
        MatchSyncUpdate full = await OpenPlanBoardAsync(ui,
            initialHand: ([card], MatchAvailableActions.Recycle | MatchAvailableActions.Inversion));
        ConcurrentQueue<long> revisions = new();
        ui.LobbyClient.OnDismantle = request => Record(request.ExpectedRevision);
        ui.LobbyClient.OnRecycle = request => Record(request.ExpectedRevision);
        ui.LobbyClient.OnInversion = request => Record(request.ExpectedRevision);
        var command = PrepareTowerAction(ui, action);
        Button confirm = ui.Button(command);
        confirm.BringIntoView();
        ui.Layout();
        Point point = confirm.TranslatePoint(confirm.Bounds.Center - confirm.Bounds.Position, ui.Window)
            ?? throw new InvalidOperationException("The action button is outside the window.");
        ui.Window.MouseDown(point, MouseButton.Left);
        await PublishPrivateVoteAsync(ui, full);
        ui.Window.MouseUp(point, MouseButton.Left);
        await (command.ExecutionTask ?? Task.CompletedTask).WaitAsync(MatchDeadline);
        return revisions.ToArray();

        MatchActionReceipt Record(long revision)
        {
            revisions.Enqueue(revision);
            return new MatchActionReceipt { MatchId = full.MatchId, Revision = 2 };
        }
    }

    private static CommunityToolkit.Mvvm.Input.IAsyncRelayCommand PrepareTowerAction(InterfaceSession ui,
        MatchBoardActionKind action)
    {
        ui.Match.SelectedCard = ui.Match.Hand.Single();
        if (action == MatchBoardActionKind.Recycled)
        {
            ui.Click(ui.Button(ui.Match.SelectRecycleCommand));
        }
        else if (action == MatchBoardActionKind.StructuralInversion)
        {
            ui.Click(ui.Button(ui.Match.SelectInversionCommand));
        }

        ui.Match.SelectedPile = ui.Match.Piles.Single();
        return action == MatchBoardActionKind.Dismantle
            ? ui.Match.DismantleTowerCommand : ui.Match.ConfirmSpecialActionCommand;
    }

    [Theory]
    [InlineData(1, false)]
    [InlineData(4, false)]
    [InlineData(4, true)]
    public async Task Ranking_ActivatePodiumOrListRow_OpensProfileOnlyOnce(int position, bool useKeyboard)
    {
        int profileVisits = await ReadAsync(async ui =>
        {
            ui.SignIn(isGuest: true);
            ui.Statistics.Rows = Enumerable.Range(1, 4).Select(index => new RankingEntry
            {
                PlayerId = Guid.NewGuid(), Username = $"Player{index}"
            }).ToList();
            TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
            ui.Ranking.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName == nameof(ui.Ranking.Rows) && ui.Ranking.Rows.Count == 4)
                {
                    ready.TrySetResult();
                }
            };
            int visits = 0;
            ui.Navigation.PageChanged += (_, page) => visits += page == NavigationPage.Profile ? 1 : 0;
            ui.Navigation.NavigateTo(NavigationPage.Ranking);
            await ready.Task.WaitAsync(MatchDeadline);
            ui.Layout();
            Guid playerId = ui.Ranking.Rows[position - 1].PlayerId;
            Button row = ui.Window.GetVisualDescendants().OfType<Button>()
                .Single(button => ReferenceEquals(button.Command, ui.Ranking.OpenProfileCommand)
                    && Equals(button.CommandParameter, playerId));

            if (useKeyboard)
            {
                row.Focus();
                ui.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            }
            else
            {
                ui.Click(row);
            }

            ui.Ranking.OpenProfileCommand.Execute(playerId);

            return visits;
        });

        Assert.Equal(1, profileVisits);
    }

    [Fact]
    public async Task Place_ServerRejectsAction_DoesNotPlayPlacementSound()
    {
        AudioCue[] sounds = await ReadAsync(async ui =>
        {
            await PlaceDuringRefreshAsync(ui, (2, MatchBoardActionKind.PresenceConfirmed, false), reject: true);
            return ui.PlayedSounds.ToArray();
        });

        Assert.DoesNotContain(AudioCue.Place, sounds);
    }

    [Fact]
    public async Task Place_ConfirmedAction_PlaysPlacementSoundOnce()
    {
        AudioCue[] sounds = await ReadAsync(async ui =>
        {
            await PlaceDuringRefreshAsync(ui, (2, MatchBoardActionKind.PresenceConfirmed, true));
            return ui.PlayedSounds.Where(cue => cue == AudioCue.Place).ToArray();
        });

        Assert.Single(sounds);
    }

    [Theory]
    [InlineData(2, MatchBoardActionKind.PresenceConfirmed, false)]
    [InlineData(6, MatchBoardActionKind.ExpulsionVoteRecorded, false)]
    [InlineData(6, MatchBoardActionKind.ExpulsionVoteRecorded, true)]
    public async Task Place_PointerDuringNonGameplayUpdate_SubmitsOneMove(int players,
        MatchBoardActionKind kind, bool doubleClick)
    {
        long[] revisions = await ReadAsync(ui => PlaceDuringRefreshAsync(ui, (players, kind, doubleClick)));

        Assert.Equal(new long[] { 1 }, revisions);
    }

    [Fact]
    public async Task Place_PointerDuringTurnChange_DoesNotSubmitAgainstObsoleteBoard()
    {
        long[] revisions = await ReadAsync(ui =>
            PlaceDuringRefreshAsync(ui, (2, MatchBoardActionKind.Placement, false)));

        Assert.Empty(revisions);
    }

    private static async Task<long[]> PlaceDuringRefreshAsync(InterfaceSession ui,
        (int Players, MatchBoardActionKind Kind, bool DoubleClick) scenario, bool reject = false)
    {
        UserSession local = ui.SignIn();
        Guid matchId = Guid.NewGuid();
        MatchSyncUpdate full = MatchBoard(matchId, local.PlayerId, scenario.Players);
        using ManualResetEventSlim releaseRead = new();
        using ManualResetEventSlim releasePlace = new();
        ConcurrentQueue<long> revisions = new();
        ui.LobbyClient.OnReadMatch = request => ReadMatch(request, full, (scenario.Kind, releaseRead));
        ui.LobbyClient.OnPlaceMatchCard = request =>
        {
            revisions.Enqueue(request.ExpectedRevision);
            releasePlace.Wait(MatchDeadline);
            if (reject)
            {
                throw new FaultException<ServiceFault>(new ServiceFault
                {
                    ErrorCode = ServiceErrorCodes.MatchStaleRevision, MessageKey = "Match.Error.Stale"
                });
            }

            return new MatchActionReceipt { MatchId = matchId, Revision = 2 };
        };
        ui.Match.Activate(matchId, RoomCode);
        Task first = WaitForBoardReadAsync(ui);
        ui.Navigation.NavigateTo(NavigationPage.Match);
        await first;
        ui.Match.SelectedCard = ui.Match.Hand.Single();
        ui.Match.SelectedPile = ui.Match.Piles.Single();
        ui.Layout();

        Task refresh = ClickDuringBoardRead(ui, new MatchBoardChanged
        {
            MatchId = matchId, LobbyCode = RoomCode, Revision = 2, ActionKind = scenario.Kind,
            PlayerUsername = string.Empty
        }, scenario.DoubleClick);
        releaseRead.Set();
        releasePlace.Set();
        await (ui.Match.PlaceCardCommand.ExecutionTask ?? Task.CompletedTask).WaitAsync(MatchDeadline);
        await refresh;

        return revisions.ToArray();
    }

    private static Task ClickDuringBoardRead(InterfaceSession ui, MatchBoardChanged notification, bool doubleClick)
    {
        Button place = ui.Button(ui.Match.PlaceCardCommand);
        place.BringIntoView();
        ui.Layout();
        Point point = place.TranslatePoint(new Point(place.Bounds.Width / 2, place.Bounds.Height / 2), ui.Window)
            ?? throw new InvalidOperationException("Place is outside the Headless window.");
        if (!place.IsEffectivelyEnabled)
        {
            throw new InvalidOperationException("Place must be enabled before pointer input.");
        }

        ui.Window.MouseDown(point, MouseButton.Left);
        Task refresh = WaitForBoardReadAsync(ui);
        ui.LobbyClient.NotifyMatchBoardChanged(notification);
        ui.Layout();
        ui.Window.MouseUp(point, MouseButton.Left);
        if (doubleClick)
        {
            ui.Window.MouseDown(point, MouseButton.Left);
            ui.Window.MouseUp(point, MouseButton.Left);
        }

        return refresh;
    }

    private static async Task WaitForBoardReadAsync(InterfaceSession ui)
    {
        TaskCompletionSource completed = new(TaskCreationOptions.RunContinuationsAsynchronously);
        ui.Match.PropertyChanged += Observe;
        try
        {
            await completed.Task.WaitAsync(MatchDeadline);
        }
        finally
        {
            ui.Match.PropertyChanged -= Observe;
        }

        void Observe(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
        {
            if (args.PropertyName == nameof(ui.Match.IsLoadingBoard) && !ui.Match.IsLoadingBoard)
            {
                completed.TrySetResult();
            }
        }
    }

    private static MatchSyncUpdate MatchBoard(Guid matchId, Guid local, int players)
    {
        DateTimeOffset now = DateTimeOffset.UtcNow;
        MatchObservation board = new()
        {
            MatchId = matchId, Revision = 1, ServerTimeUtc = now, TurnDeadlineUtc = now.AddMinutes(5),
            CurrentTurnPlayerId = local, RoundNumber = 1,
            Players = { new MatchBoardPlayer { PlayerId = local, Username = "Local" } },
            Piles = { new MatchBoardPile { Position = 1, TopCardNumber = 12, CardCount = 1 } }
        };
        board.Players.AddRange(Enumerable.Range(1, players - 1).Select(index =>
            new MatchBoardPlayer { PlayerId = Guid.NewGuid(), Username = $"Player{index}" }));
        MatchSyncUpdate update = MatchReads.Present(board,
            new MatchPrivateHand { MatchId = matchId, PlayerId = local, Revision = 1, Cards = { 15 } });
        update.Cursor = MatchCursor((matchId, local, Guid.NewGuid()), 1, MatchBoardActionKind.Placement);
        return update;
    }

    private static MatchSyncUpdate ReadMatch(MatchSyncRequest request, MatchSyncUpdate full,
        (MatchBoardActionKind Kind, ManualResetEventSlim Release) pending)
    {
        if (request.Known is not { } before)
        {
            return full;
        }

        if (!pending.Release.Wait(MatchDeadline))
        {
            throw new TimeoutException("The test did not release the background board read.");
        }

        MatchSyncUpdate update = new()
        {
            Cursor = before, BaseRevision = before.Revision, ServerTimeUtc = full.ServerTimeUtc
        };
        if (before.Revision != 2)
        {
            update.Cursor = MatchCursor((before.MatchId, before.PlayerId, before.Instance), 2, pending.Kind);
            update.Voting = pending.Kind == MatchBoardActionKind.ExpulsionVoteRecorded ? new MatchVoting() : null;
            update.Presence = pending.Kind == MatchBoardActionKind.PresenceConfirmed ? new MatchPresence() : null;
            update.Turn = pending.Kind == MatchBoardActionKind.Placement ? new MatchTurn() : null;
        }

        return update;
    }

    private static MatchSyncCursor MatchCursor((Guid Match, Guid Player, Guid Instance) identity, long revision,
        MatchBoardActionKind kind)
    {
        return new MatchSyncCursor
        {
            MatchId = identity.Match, PlayerId = identity.Player, Instance = identity.Instance, Revision = revision,
            Piles = 1, Players = 1, RecentMoves = 1, Rounds = 1, Hand = 1,
            Turn = kind == MatchBoardActionKind.Placement ? revision : 1,
            Presence = kind == MatchBoardActionKind.PresenceConfirmed ? revision : 1,
            Voting = kind == MatchBoardActionKind.ExpulsionVoteRecorded ? revision : 1
        };
    }

    [Fact]
    public async Task Login_ValidCredentials_ShowsHomeView()
    {
        bool showsHome = await ReadLoginAsync(AllowLogin, static ui => ui.ShowsView<HomeView>());

        Assert.True(showsHome);
    }

    [Fact]
    public async Task Login_RejectedCredentials_KeepsAccessView()
    {
        bool showsAccess = await ReadLoginAsync(RejectLogin, static ui => ui.ShowsView<AccessView>());

        Assert.True(showsAccess);
    }

    [Theory]
    [InlineData("es", "Usuario o contraseña incorrectos.")]
    [InlineData("en", "Incorrect username or password.")]
    public async Task Login_RejectedCredentials_ShowsLocalizedError(string language, string expected)
    {
        bool showsError = await ReadLoginAsync(RejectLogin, ui => ui.ShowsText(expected), language);

        Assert.True(showsError);
    }

    [Fact]
    public async Task Login_RejectedCredentials_ReenablesLoginButton()
    {
        bool canRetry = await ReadLoginAsync(RejectLogin, static ui => ui.Button(ui.Access.LoginCommand)
            .IsEffectivelyEnabled);

        Assert.True(canRetry);
    }

    [Fact]
    public async Task Login_RejectedCredentials_PreservesEnteredUsername()
    {
        string? username = await ReadLoginAsync(RejectLogin,
            static ui => ui.Control<TextBox>("txtAccessUsername").Text);

        Assert.Equal(Username, username);
    }

    [Fact]
    public async Task Login_EmptyCredentials_ShowsValidation()
    {
        bool visible = await ReadAsync(async ui =>
        {
            await ui.InitializeAccessAsync();
            await ui.ClickAsync(ui.Access.LoginCommand);
            return ui.ShowsText(ui.Text.Get("Access.MissingCredentials"));
        });

        Assert.True(visible);
    }

    [Fact]
    public async Task Login_UnreachableServer_ShowsTransportError()
    {
        bool visible = await ReadLoginAsync(ui => ui.Sessions.Begin = _ =>
                ClientResult<SignInStep>.TechnicalFailure(FailureKind.ServerUnreachable),
            static ui => ui.ShowsText(ui.Text.Get("Error.Connection")));

        Assert.True(visible);
    }

    [Fact]
    public async Task TypeText_LoginUsername_EnforcesCharacterLimit()
    {
        int length = await ReadAsync(ui =>
        {
            TextBox editor = ui.Control<TextBox>("txtAccessUsername");
            ui.TypeText(editor, new string('a', RegistrationRules.UsernameMaximumLength + 1));
            return Task.FromResult(editor.Text?.Length ?? 0);
        });

        Assert.Equal(RegistrationRules.UsernameMaximumLength, length);
    }

    [Fact]
    public async Task Guest_ValidSession_ShowsHomeView()
    {
        bool showsHome = await ReadAsync(async ui =>
        {
            ui.Sessions.Guest = () => ClientResult<UserSession>.Success(ui.SignIn(isGuest: true));
            await ui.InitializeAccessAsync();
            await ui.ClickAsync(ui.Access.GuestCommand);
            return ui.ShowsView<HomeView>();
        });

        Assert.True(showsHome);
    }

    [Fact]
    public async Task OpenPlay_FromHome_ShowsPlayView()
    {
        bool showsPlay = await ReadAsync(ui =>
        {
            OpenHome(ui);
            ui.Click(ui.Button(ui.Home.OpenPlayCommand));
            return Task.FromResult(ui.ShowsView<PlayView>());
        });

        Assert.True(showsPlay);
    }

    [Fact]
    public async Task OpenSocial_FromHome_ShowsSocialView()
    {
        bool showsSocial = await ReadAsync(ui =>
        {
            OpenHome(ui);
            ui.Click(ui.Button(ui.Home.OpenSocialCommand));
            return Task.FromResult(ui.ShowsView<SocialView>());
        });

        Assert.True(showsSocial);
    }

    [Fact]
    public async Task SelectTab_FromSocial_UpdatesViewModelBinding()
    {
        int selected = await ReadAsync(ui =>
        {
            OpenHome(ui);
            ui.Click(ui.Button(ui.Home.OpenSocialCommand));
            TabControl tabs = ui.Window.GetVisualDescendants().OfType<TabControl>().Single();
            ui.Click((TabItem)tabs.Items[1]!);
            return Task.FromResult(ui.Social.SelectedTabIndex);
        });

        Assert.Equal(1, selected);
    }

    [Fact]
    public async Task OpenPlay_Guest_HidesRoomCreation()
    {
        bool visible = await ReadAsync(ui =>
        {
            ui.SignIn(isGuest: true);
            ui.Navigation.NavigateTo(NavigationPage.Play);
            ui.Layout();
            return Task.FromResult(ui.Control<Border>("brdCreateLobby").IsEffectivelyVisible);
        });

        Assert.False(visible);
    }

    [Fact]
    public async Task JoinCode_ShortCode_DisablesJoinButton()
    {
        bool enabled = await ReadAsync(ui =>
        {
            OpenPlay(ui);
            ui.TypeText(CodeEditor(ui), "ABC");

            return Task.FromResult(ui.Button(ui.Play.JoinCodeCommand).IsEffectivelyEnabled);
        });

        Assert.False(enabled);
    }

    [Fact]
    public async Task TypeText_AfterInvalidCode_ClearsStaleValidation()
    {
        bool visible = await ReadAsync(async ui =>
        {
            OpenPlay(ui);
            TextBox editor = CodeEditor(ui);
            ui.TypeText(editor, "ABC");
            await ui.Play.JoinCodeCommand.ExecuteAsync(null);
            ui.TypeText(editor, "234");
            return ui.ShowsText(ui.Text.Get("Play.CodeLength"));
        });

        Assert.False(visible);
    }

    [Fact]
    public async Task CreateRoom_RegisteredPlayer_ShowsLobbyView()
    {
        bool showsLobby = await ReadAsync(async ui =>
        {
            OpenPlay(ui);
            await ui.ClickAsync(ui.Play.CreateCommand);
            return ui.ShowsView<LobbyView>();
        });

        Assert.True(showsLobby);
    }

    [Fact]
    public async Task JoinCode_ValidCode_ShowsLobbyView()
    {
        bool showsLobby = await ReadAsync(async ui =>
        {
            OpenPlay(ui);
            ui.TypeText(CodeEditor(ui), RoomCode);
            await ui.ClickAsync(ui.Play.JoinCodeCommand);
            return ui.ShowsView<LobbyView>();
        });

        Assert.True(showsLobby);
    }

    [Fact]
    public async Task Login_PendingRequest_DisablesLoginButton()
    {
        bool canClick = await ReadAsync(async ui =>
        {
            await ui.InitializeAccessAsync();
            ui.TypeText(ui.Control<TextBox>("txtAccessUsername"), Username);
            ui.TypeText(ui.Control<TextBox>("txtAccessPassword"), Password);
            using ManualResetEventSlim release = new(false);
            ui.Sessions.Begin = _ =>
            {
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not release the controlled login.");
                }

                return ClientResult<SignInStep>.BusinessFailure(ServiceErrorCodes.InvalidCredentials,
                    ServiceMessageKeys.InvalidCredentials);
            };
            Button button = ui.Button(ui.Access.LoginCommand);

            try
            {
                ui.Click(button);
                Task pending = ui.Access.LoginCommand.ExecutionTask
                    ?? throw new InvalidOperationException("The login button did not start the request.");
                bool isEnabled = button.IsEffectivelyEnabled;
                release.Set();
                await pending;
                return isEnabled;
            }
            finally
            {
                release.Set();
            }
        });

        Assert.False(canClick);
    }

    [Fact]
    public async Task SendMessage_ModerationRejection_UsesThemeErrorBrush()
    {
        bool usesErrorBrush = await ReadAsync(async ui =>
        {
            OpenPlay(ui);
            await ui.ClickAsync(ui.Play.CreateCommand);
            ui.Chat.OnSend = _ => ClientResult<bool>.BusinessFailure(ServiceErrorCodes.ChatLanguageBlocked,
                ServiceMessageKeys.ChatLanguageBlocked);
            ui.TypeText(ui.Control<TextBox>("txtLobbyMessage"), "fixture");
            await ui.ClickAsync(ui.Lobby.SendMessageCommand);
            TextBlock notice = ui.Window.GetVisualDescendants().OfType<TextBlock>().Single(block =>
                block.IsEffectivelyVisible && block.Text == ui.Text.Get("Chat.ExplicitContent"));
            return Application.Current!.TryGetResource("ColorError", notice.ActualThemeVariant, out object? brush)
                && brush is ISolidColorBrush expected && notice.Foreground is ISolidColorBrush actual
                && actual.Color == expected.Color;
        });

        Assert.True(usesErrorBrush);
    }

    private static Task<T> ReadAsync<T>(Func<InterfaceSession, Task<T>> read, string language = "es",
        IUserSettingsStore? store = null)
    {
        return ReadAsync(read, () => new InterfaceSession(language, store));
    }

    private static async Task<T> ReadAsync<T>(Func<InterfaceSession, Task<T>> read, Func<InterfaceSession> open)
    {
        using HeadlessUnitTestSession headless = HeadlessUnitTestSession.StartNew(typeof(HeadlessApp));
        return await headless.Dispatch(async () =>
        {
            using InterfaceSession ui = open();
            ui.Open();
            return await read(ui);
        }, CancellationToken.None);
    }

    private static Task<T> ReadLoginAsync<T>(Action<InterfaceSession> arrange, Func<InterfaceSession, T> read,
        string language = "es")
    {
        return ReadAsync(async ui =>
        {
            arrange(ui);
            await ui.InitializeAccessAsync();
            ui.TypeText(ui.Control<TextBox>("txtAccessUsername"), Username);
            ui.TypeText(ui.Control<TextBox>("txtAccessPassword"), Password);
            await ui.ClickAsync(ui.Access.LoginCommand);
            return read(ui);
        }, language);
    }

    private static void AllowLogin(InterfaceSession ui)
    {
        ui.Sessions.Begin = request => request.Username == Username && request.Password == Password
            ? ClientResult<SignInStep>.Success(new SignInStep { Session = ui.SignIn() })
            : ClientResult<SignInStep>.BusinessFailure(ServiceErrorCodes.InvalidCredentials,
                ServiceMessageKeys.InvalidCredentials);
    }

    private static void RejectLogin(InterfaceSession ui)
    {
        ui.Sessions.Begin = _ => ClientResult<SignInStep>.BusinessFailure(ServiceErrorCodes.InvalidCredentials,
            ServiceMessageKeys.InvalidCredentials);
    }

    private static void OpenHome(InterfaceSession ui)
    {
        ui.SignIn();
        ui.Navigation.NavigateTo(NavigationPage.Home);
        ui.Layout();
    }

    private static void OpenPlay(InterfaceSession ui)
    {
        ui.SignIn();
        ui.Navigation.NavigateTo(NavigationPage.Play);
        ui.Layout();
    }

    private static LimitedTextBox CodeEditor(InterfaceSession ui)
    {
        return ui.Window.GetVisualDescendants().OfType<LimitedTextBox>().Single(editor =>
            editor.Classes.Contains("lobby-code"));
    }
}

using System.ServiceModel;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions.Interfaces;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Services;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Social;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Social;

public sealed class LobbyInvitationsViewModelTests
{
    [Fact]
    public async Task AcceptInvitation_Valid_ConfirmsResult()
    {
        TestContext test = Create();
        string accepted = "AAAAAA";
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = accepted });
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "BBBBBB" });

        bool result = await test.Invitations.AcceptInvitationAsync(accepted);

        Assert.True(result);
    }

    [Fact]
    public async Task AcceptInvitation_Valid_HasOnePendingInvitations()
    {
        TestContext test = Create();
        string accepted = "AAAAAA";
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = accepted });
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "BBBBBB" });

        bool result = await test.Invitations.AcceptInvitationAsync(accepted);

        Assert.Single(test.Invitations.PendingInvitations);
    }

    [Fact]
    public async Task AcceptInvitation_Valid_MatchesLobbyCode()
    {
        TestContext test = Create();
        string accepted = "AAAAAA";
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = accepted });
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "BBBBBB" });

        bool result = await test.Invitations.AcceptInvitationAsync(accepted);

        Assert.Equal("BBBBBB", test.Invitations.PendingInvitations[0].LobbyCode);
    }

    [Fact]
    public async Task AcceptInvitation_Valid_MatchesCurrentPageLobby()
    {
        TestContext test = Create();
        string accepted = "AAAAAA";
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = accepted });
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "BBBBBB" });

        bool result = await test.Invitations.AcceptInvitationAsync(accepted);

        Assert.Equal(NavigationPage.Lobby, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task AcceptInvitation_ServerRejects_RejectsResult()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Social);
        test.LobbyClient.JoinFailure = new FaultException<ServiceFault>(
            new ServiceFault { ErrorCode = ServiceErrorCodes.LobbyNotFound,
                MessageKey = ServiceMessageKeys.LobbyNotFound },
            new FaultReason("Not found"));
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "AAAAAA" });
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "BBBBBB" });

        bool result = await test.Invitations.AcceptInvitationAsync("AAAAAA");

        Assert.False(result);
    }

    [Fact]
    public async Task AcceptInvitation_ServerRejects_MatchesPendingInvitations()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Social);
        test.LobbyClient.JoinFailure = new FaultException<ServiceFault>(
            new ServiceFault { ErrorCode = ServiceErrorCodes.LobbyNotFound,
                MessageKey = ServiceMessageKeys.LobbyNotFound },
            new FaultReason("Not found"));
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "AAAAAA" });
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "BBBBBB" });

        bool result = await test.Invitations.AcceptInvitationAsync("AAAAAA");

        Assert.Equal(2, test.Invitations.PendingInvitations.Count);
    }

    [Fact]
    public async Task AcceptInvitation_ServerRejects_MatchesErrorMessage()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Social);
        test.LobbyClient.JoinFailure = new FaultException<ServiceFault>(
            new ServiceFault { ErrorCode = ServiceErrorCodes.LobbyNotFound,
                MessageKey = ServiceMessageKeys.LobbyNotFound },
            new FaultReason("Not found"));
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "AAAAAA" });
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "BBBBBB" });

        bool result = await test.Invitations.AcceptInvitationAsync("AAAAAA");

        Assert.Equal("No se encontró la sala.", test.Invitations.ErrorMessage);
    }

    [Fact]
    public async Task AcceptInvitation_ServerRejects_MatchesCurrentPageSocial()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Social);
        test.LobbyClient.JoinFailure = new FaultException<ServiceFault>(
            new ServiceFault { ErrorCode = ServiceErrorCodes.LobbyNotFound,
                MessageKey = ServiceMessageKeys.LobbyNotFound },
            new FaultReason("Not found"));
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "AAAAAA" });
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "BBBBBB" });

        bool result = await test.Invitations.AcceptInvitationAsync("AAAAAA");

        Assert.Equal(NavigationPage.Social, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task AcceptInvitation_StaleResponse_DoesNotNavigateOrRemove()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Social);
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "AAAAAA" });
        using ManualResetEventSlim started = new(false);
        using ManualResetEventSlim release = new(false);
        test.LobbyClient.OnJoin = _ =>
        {
            started.Set();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("Synchronization timeout");
            }
            return new LobbyAdmission { LobbyCode = "AAAAAA", HostPlayerId = Guid.NewGuid() };
        };

        Task<bool> pending = test.Invitations.AcceptInvitationAsync("AAAAAA");
        Assert.True(started.Wait(TimeSpan.FromSeconds(5)));
        try
        {
            test.PlayerSession.SetSession(new UserSession
            {
                PlayerId = Guid.NewGuid(),
                Username = "replacement",
                Token = "replacement-token",
                ExpiresAt = DateTime.UtcNow.AddHours(1),
                IsGuest = false
            });
        }
        finally
        {
            release.Set();
        }
        bool result = await pending;

        Assert.False(result);
        Assert.Single(test.Invitations.PendingInvitations);
        Assert.Equal(NavigationPage.Social, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task DeclineInvitation_NewSessionDuringMutation_DiscardsReplyAndSkipsRefresh()
    {
        TimeSpan deadline = TimeSpan.FromSeconds(5);
        TestContext test = Create();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        int calls = 0;
        test.InvitationClient.OnDecline = () =>
        {
            Interlocked.Increment(ref calls);
            entered.TrySetResult();
            if (!release.Wait(deadline))
            {
                throw new TimeoutException();
            }

            return ClientResult<bool>.Success(true);
        };

        test.Invitations.DeclinedCode = "AAAAAA";
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "AAAAAA" });
        Task pending = test.Invitations.DeclineCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(deadline);
        try
        {
            Assert.False(test.Invitations.DeclineCommand.CanExecute(null));
            test.PlayerSession.SetSession(new UserSession
            {
                PlayerId = Guid.NewGuid(), Username = "replacement", Token = "replacement-token",
                ExpiresAt = DateTime.UtcNow.AddHours(1)
            });
            test.Invitations.Reset();
            test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "BBBBBB" });
        }
        finally
        {
            release.Set();
        }

        await pending.WaitAsync(deadline);
        Assert.False(test.Invitations.IsBusy);
        Assert.Equal(1, calls);
        Assert.Equal(0, test.InvitationClient.Refreshes);
        Assert.Equal("BBBBBB", Assert.Single(test.Invitations.PendingInvitations).LobbyCode);
    }

    [Fact]
    public async Task Play_AccountChanged_UpdatesCreationAndPreservesGuestJoin()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.OnNavigatedTo();
        Assert.True(test.Play.CanCreateLobby);
        Assert.False(test.Play.ShowCreationNotice);
        Assert.True(test.Play.CreateCommand.CanExecute(null));

        test.Play.OnNavigatedFrom();
        test.PlayerSession.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "guest", Token = "guest-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1), IsGuest = true
        });
        test.Play.OnNavigatedTo();

        Assert.False(test.Play.CanCreateLobby);
        Assert.True(test.Play.ShowCreationNotice);
        Assert.False(test.Play.CreateCommand.CanExecute(null));
        await test.Play.CreateCommand.ExecuteAsync(null);
        Assert.Equal(0, test.LobbyClient.Creations);

        test.Play.LobbyCode = "ABC234";
        await test.Play.JoinCodeCommand.ExecuteAsync(null);
        Assert.Equal(1, test.LobbyClient.Joins);
        Assert.Equal(NavigationPage.Lobby, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task Play_CreatingRoom_BlocksSecondCreateAndJoin()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        test.LobbyClient.OnCreate = (isPublic, capacity) =>
        {
            entered.TrySetResult();
            Assert.False(isPublic);
            Assert.Equal(5, capacity);
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            return "AAAAAA";
        };
        test.Play.PrivateRoomCommand.Execute(null);
        test.Play.MaxPlayers = 5;
        test.Play.LobbyCode = "BBBBBB";

        Task pending = test.Play.CreateCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await test.Play.CreateCommand.ExecuteAsync(null);
            await test.Play.JoinCodeCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }
        await pending;

        Assert.Equal(1, test.LobbyClient.Creations);
        Assert.Equal(0, test.LobbyClient.Joins);
        Assert.Equal(NavigationPage.Lobby, test.Navigator.CurrentPage);
        Assert.Equal(4, test.Lobby.FreePlaces);
    }

    [Fact]
    public async Task Play_JoiningRoom_SkipsConcurrentJoinAndDiscardsReplyAfterNavigation()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        test.LobbyClient.OnJoin = code =>
        {
            entered.TrySetResult();
            Assert.Equal("ABC234", code);
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            return new LobbyAdmission { LobbyCode = code, MaxPlayers = 6, IsPublic = true };
        };
        test.Play.LobbyCode = " abc234 ";

        Task pending = test.Play.JoinCodeCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await test.Play.JoinCodeCommand.ExecuteAsync(null);
            test.Play.OnNavigatedFrom();
            test.Navigator.NavigateTo(NavigationPage.Home);
        }
        finally
        {
            release.Set();
        }
        await pending;

        Assert.Equal(1, test.LobbyClient.Joins);
        Assert.Equal(NavigationPage.Home, test.Navigator.CurrentPage);
        Assert.Empty(test.Lobby.LobbyCode);
    }

    [Theory]
    [InlineData("ABC2345")]
    [InlineData("ABC23")]
    [InlineData("")]
    [InlineData("ABO234")]
    [InlineData("ＡBC234")]
    public async Task Play_InvalidCode_MatchesLobbyCode(string input)
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.LobbyCode = input;

        await test.Play.JoinCodeCommand.ExecuteAsync(null);

        Assert.Equal(input, test.Play.LobbyCode);
    }

    [Theory]
    [InlineData("ABC2345", "Play.CodeLength")]
    [InlineData("ABC23", "Play.CodeLength")]
    [InlineData("", "Play.CodeLength")]
    [InlineData("ABO234", "Play.CodeAlphabet")]
    [InlineData("ＡBC234", "Play.CodeAlphabet")]
    public async Task Play_InvalidCode_MatchesCodeError(string input, string key)
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.LobbyCode = input;

        await test.Play.JoinCodeCommand.ExecuteAsync(null);

        Assert.Equal(key, test.Play.CodeError);
    }

    [Theory]
    [InlineData("ABC2345")]
    [InlineData("ABC23")]
    [InlineData("")]
    [InlineData("ABO234")]
    [InlineData("ＡBC234")]
    public async Task Play_InvalidCode_MatchesJoins(string input)
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.LobbyCode = input;

        await test.Play.JoinCodeCommand.ExecuteAsync(null);

        Assert.Equal(0, test.LobbyClient.Joins);
    }

    [Theory]
    [InlineData("accepted", "Lobby.InviteSent", "")]
    [InlineData("duplicate", "", "Lobby.InviteUnavailable")]
    [InlineData("full", "", ServiceMessageKeys.LobbyFull)]
    [InlineData("timeout", "", "Error.Timeout")]
    public async Task InvitePicker_ServerReply_PresentsResult(string outcome, string confirmation, string error)
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        test.InvitationClient.OnSend = (_, targets) =>
        {
            Assert.Equal(friend.PlayerId, Assert.Single(targets));
            test.InvitationClient.Invitable = [];
            return outcome switch
            {
                "accepted" => ClientResult<List<Guid>>.Success([friend.PlayerId]),
                "duplicate" => ClientResult<List<Guid>>.Success([]),
                "full" => ClientResult<List<Guid>>.BusinessFailure(ServiceErrorCodes.LobbyFull,
                    ServiceMessageKeys.LobbyFull),
                _ => throw new TimeoutException()
            };
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);

        await picker.InviteCommand.ExecuteAsync(Assert.Single(picker.Page.Items));

        Assert.Equal(confirmation, picker.Confirmation);
        Assert.Equal(error, picker.ErrorMessage);
        Assert.False(picker.IsBusy);
        Assert.Equal(1, test.InvitationClient.Sends);
        if (outcome != "timeout")
        {
            Assert.True(picker.IsEmpty);
        }
    }

    [Fact]
    public async Task InvitePicker_LoadingAndFailedLoad_AllowsCloseAndRetry()
    {
        TestContext test = Create();
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        FriendEntry late = new() { PlayerId = Guid.NewGuid(), Username = "LateFriend" };
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        test.InvitationClient.OnRead = () =>
        {
            entered.TrySetResult();
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            return ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(new()
            {
                Items = [late]
            });
        };
        Task opening = picker.ToggleCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.True(picker.Page.IsLoading);
            Assert.True(picker.ToggleCommand.CanExecute(null));
            await picker.ToggleCommand.ExecuteAsync(null);
            Assert.False(picker.IsOpen);
        }
        finally
        {
            release.Set();
        }

        await opening;
        Assert.Empty(picker.Page.Items);
        test.InvitationClient.OnRead = () => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>
            .TechnicalFailure(FailureKind.Timeout);
        await picker.ToggleCommand.ExecuteAsync(null);
        Assert.Equal("Error.Timeout", picker.Page.Error);
        Assert.False(picker.IsEmpty);
        test.InvitationClient.OnRead = null;
        await picker.RefreshCommand.ExecuteAsync(null);
        Assert.True(picker.IsEmpty);
        Assert.True(picker.CanInvite);
    }

    [Fact]
    public async Task InvitePicker_ConfirmedFriendReturnedAgain_PreventsDuplicateInvite()
    {
        TestContext test = Create();
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "InterestedFriend" };
        test.InvitationClient.Invitable = [friend];
        test.InvitationClient.OnSend = (_, targets) => ClientResult<List<Guid>>.Success(targets);
        picker.SetRoom("AAAAAA");

        await picker.ToggleCommand.ExecuteAsync(null);
        await picker.InviteCommand.ExecuteAsync(friend);
        Assert.Equal("Lobby.InviteSent", picker.Confirmation);
        await picker.ToggleCommand.ExecuteAsync(null);
        await picker.ToggleCommand.ExecuteAsync(null);

        Assert.False(picker.InviteCommand.CanExecute(friend));
        await picker.InviteCommand.ExecuteAsync(friend);
        Assert.Equal(1, test.InvitationClient.Sends);
    }

    [Fact]
    public async Task InvitePicker_ChangingRoomsWhileSending_DiscardsTheLateConfirmation()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        test.InvitationClient.OnSend = (code, _) =>
        {
            entered.TrySetResult();
            Assert.Equal("AAAAAA", code);
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            return ClientResult<List<Guid>>.Success([friend.PlayerId]);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);
        Task sending = picker.InviteCommand.ExecuteAsync(Assert.Single(picker.Page.Items));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            Assert.False(picker.InviteCommand.CanExecute(friend));
            picker.SetRoom("BBBBBB");
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await sending;

        Assert.Empty(picker.Confirmation);
        Assert.Empty(picker.ErrorMessage);
        Assert.False(picker.IsBusy);
        Assert.Equal(1, test.InvitationClient.Sends);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(int.MaxValue)]
    public async Task Play_InvalidCapacity_MatchesErrorMessage(int capacity)
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.MaxPlayers = capacity;

        await test.Play.CreateCommand.ExecuteAsync(null);

        Assert.Equal("Play.InvalidCapacity", test.Play.ErrorMessage);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(7)]
    [InlineData(int.MaxValue)]
    public async Task Play_InvalidCapacity_MatchesCreations(int capacity)
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.MaxPlayers = capacity;

        await test.Play.CreateCommand.ExecuteAsync(null);

        Assert.Equal(0, test.LobbyClient.Creations);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound)]
    [InlineData(ServiceErrorCodes.LobbyFull, ServiceMessageKeys.LobbyFull)]
    [InlineData(ServiceErrorCodes.LobbyAlreadyStarted, ServiceMessageKeys.LobbyAlreadyStarted)]
    public async Task Play_JoiningAStalePublicRoom_RefreshesOnceAndPreservesError(string code, string key)
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        LobbySummary room = new() { LobbyCode = "ABC234", HostUsername = "TowerFriend",
            CurrentPlayers = 1, MaxPlayers = 2 };
        test.LobbyClient.PublicRooms = [room];
        await test.Play.RefreshPublicCommand.ExecuteAsync(null);
        test.LobbyClient.PublicRooms = [];
        test.LobbyClient.JoinFailure = new FaultException<ServiceFault>(
            new ServiceFault { ErrorCode = code, MessageKey = key }, new FaultReason(code));

        await test.Play.JoinPublicCommand.ExecuteAsync(Assert.Single(test.Play.PublicLobbies));

        Assert.Equal(2, test.LobbyClient.PublicReads);
        Assert.Empty(test.Play.PublicLobbies);
        Assert.Equal(new FakeLocalizer().Get(key), test.Play.ErrorMessage);
        Assert.Equal(NavigationPage.Play, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task Lobby_ReadyState_EnablesStartOnlyAfterBothPlayersAreConfirmed()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        Guid self = TestValue.Require(test.PlayerSession.PlayerId);
        Guid guest = Guid.NewGuid();
        test.Lobby.Members.Add(new LobbyMember { PlayerId = guest, Username = "Other" });
        test.LobbyClient.OnReady = (_, _) => new LobbyPreparation
        {
            LobbyCode = test.Lobby.LobbyCode, HostPlayerId = self, Revision = 1, ReadyPlayerIds = [self]
        };
        await test.Lobby.ToggleReadyCommand.ExecuteAsync(null);
        Assert.True(test.Lobby.IsReady);
        Assert.False(test.Lobby.CanStart);

        test.LobbyClient.OnReady = (_, _) => new LobbyPreparation
        {
            LobbyCode = test.Lobby.LobbyCode, HostPlayerId = self, Revision = 2, ReadyPlayerIds = [self, guest]
        };
        await test.Lobby.ToggleReadyCommand.ExecuteAsync(null);

        Assert.True(test.Lobby.CanStart);
        Assert.All(test.Lobby.MemberRows, row => Assert.True(row.IsReady));
    }

    [Fact]
    public async Task Lobby_ConcurrentChatAndLaterDraft_SendsOnceAndKeepsTheNewDraft()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        test.Chat.OnSend = text =>
        {
            entered.TrySetResult();
            Assert.Equal("Mañana  voy.", text);
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            return ClientResult<bool>.Success(true);
        };
        test.Lobby.MessageText = "  Man\u0303ana  voy. ";
        Task sending = test.Lobby.SendMessageCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await test.Lobby.SendMessageCommand.ExecuteAsync(null);
            Assert.Equal("Chat.Sending", test.Lobby.ChatStatus);
            test.Lobby.MessageText = "Nueva torre";
        }
        finally
        {
            release.Set();
        }

        await sending;
        Assert.Equal(1, test.Chat.Sends);
        Assert.Equal("Nueva torre", test.Lobby.MessageText);
        Assert.Empty(test.Lobby.ChatStatus);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.ChatLanguageBlocked, ServiceMessageKeys.ChatLanguageBlocked, true)]
    [InlineData(ServiceErrorCodes.LobbyChatNotAllowed, ServiceMessageKeys.LobbyChatNotAllowed, false)]
    public async Task Lobby_RejectedChat_LeavesDraftAndShowsSpecificError(string code, string key, bool moderated)
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Chat.OnSend = _ => ClientResult<bool>.BusinessFailure(code, key);
        test.Lobby.MessageText = "Un mensaje";

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal("Un mensaje", test.Lobby.MessageText);
        Assert.Equal(key, test.Lobby.ChatStatus);
        Assert.Equal(moderated, test.Lobby.Messages.Any(row => row.IsNotice));
    }

    [Fact]
    public async Task Lobby_OversizedDraft_MatchesMessageText()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        string oversized = new string('a', MatchChatRules.MaximumInputLength + 1);
        test.Lobby.MessageText = oversized;

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal(oversized, test.Lobby.MessageText);
    }

    [Fact]
    public async Task Lobby_OversizedDraft_MatchesChatStatus()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        string oversized = new string('a', MatchChatRules.MaximumInputLength + 1);
        test.Lobby.MessageText = oversized;

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal("Chat.TooLong", test.Lobby.ChatStatus);
    }

    [Fact]
    public async Task Lobby_OversizedDraft_MatchesChatLengthLabel()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        string oversized = new string('a', MatchChatRules.MaximumInputLength + 1);
        test.Lobby.MessageText = oversized;

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal(">30/30", test.Lobby.ChatLengthLabel);
    }

    [Fact]
    public async Task Lobby_OversizedDraft_MatchesSends()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        string oversized = new string('a', MatchChatRules.MaximumInputLength + 1);
        test.Lobby.MessageText = oversized;

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal(0, test.Chat.Sends);
    }

    [Fact]
    public async Task Lobby_RoomClosed_MatchesCurrentPagePlay()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        string code = test.Lobby.LobbyCode;
        test.Navigator.PageChanged += (_, page) =>
        {
            if (page == NavigationPage.Play)
            {
                test.Play.OnNavigatedTo();
            }
        };
        test.LobbyClient.OnReady = (_, _) => new LobbyPreparation { LobbyCode = code, Revision = 1, IsClosed = true };

        await test.Lobby.ToggleReadyCommand.ExecuteAsync(null);

        Assert.Equal(NavigationPage.Play, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task Lobby_RoomClosed_LeavesLobbyCodeEmpty()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        string code = test.Lobby.LobbyCode;
        test.Navigator.PageChanged += (_, page) =>
        {
            if (page == NavigationPage.Play)
            {
                test.Play.OnNavigatedTo();
            }
        };
        test.LobbyClient.OnReady = (_, _) => new LobbyPreparation { LobbyCode = code, Revision = 1, IsClosed = true };

        await test.Lobby.ToggleReadyCommand.ExecuteAsync(null);

        Assert.Empty(test.Lobby.LobbyCode);
    }

    [Fact]
    public async Task Lobby_RoomClosed_LeavesMembersEmpty()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        string code = test.Lobby.LobbyCode;
        test.Navigator.PageChanged += (_, page) =>
        {
            if (page == NavigationPage.Play)
            {
                test.Play.OnNavigatedTo();
            }
        };
        test.LobbyClient.OnReady = (_, _) => new LobbyPreparation { LobbyCode = code, Revision = 1, IsClosed = true };

        await test.Lobby.ToggleReadyCommand.ExecuteAsync(null);

        Assert.Empty(test.Lobby.Members);
    }

    [Fact]
    public async Task Lobby_RoomClosed_MatchesErrorMessage()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        string code = test.Lobby.LobbyCode;
        test.Navigator.PageChanged += (_, page) =>
        {
            if (page == NavigationPage.Play)
            {
                test.Play.OnNavigatedTo();
            }
        };
        test.LobbyClient.OnReady = (_, _) => new LobbyPreparation { LobbyCode = code, Revision = 1, IsClosed = true };

        await test.Lobby.ToggleReadyCommand.ExecuteAsync(null);

        Assert.Equal("Lobby.WaitingRoomClosed", test.Play.ErrorMessage);
    }

    [Fact]
    public async Task Lobby_EmptyDraftAndSuccessfulSend_RejectsEmptyAndResetsCounter()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        Assert.Empty(test.Lobby.ChatStatus);
        test.Lobby.MessageText = "   ";

        Assert.False(test.Lobby.SendMessageCommand.CanExecute(null));
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);
        Assert.Empty(test.Lobby.ChatStatus);
        Assert.Equal(0, test.Chat.Sends);

        test.Lobby.MessageText = "Una jugada";
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal(1, test.Chat.Sends);
        Assert.Empty(test.Lobby.MessageText);
        Assert.Empty(test.Lobby.ChatStatus);
        Assert.Equal("0/30", test.Lobby.ChatLengthLabel);
    }

    [Fact]
    public async Task Lobby_LoggingOutDuringSend_IgnoresLateResultInNewSession()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        test.Chat.OnSend = _ =>
        {
            entered.TrySetResult();
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            return ClientResult<bool>.BusinessFailure(ServiceErrorCodes.ChatLanguageBlocked,
                ServiceMessageKeys.ChatLanguageBlocked);
        };
        test.Lobby.MessageText = "Texto anterior";
        Task sending = test.Lobby.SendMessageCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            test.PlayerSession.SetSession(new UserSession
            {
                PlayerId = Guid.NewGuid(), Username = "Next", Token = "replacement-token",
                ExpiresAt = DateTime.UtcNow.AddHours(1)
            });
            test.Lobby.ResetState();
            await test.Lobby.CreateAsync((true, 2));
            test.Lobby.MessageText = "Texto nuevo";
        }
        finally
        {
            release.Set();
        }

        await sending;
        Assert.Equal("Texto nuevo", test.Lobby.MessageText);
        Assert.Empty(test.Lobby.Messages);
        Assert.Empty(test.Lobby.ChatStatus);
    }

    private static TestContext Create()
    {
        PlayerSession sessions = new(TimeProvider.System);
        sessions.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(),
            Username = "registered",
            Token = "test-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1),
            IsGuest = false
        });
        Navigator navigator = new();
        ITextLocalizer text = new FakeLocalizer();
        IClientErrorText errors = new ClientErrorText(text);
        SessionGuard guard = new(sessions, navigator, new FakeTransportCleaner());
        UiServices uiServices = new(errors, text, guard);
        UiNavigationContext ui = new(navigator, uiServices);
        FakeLobbyClient lobbyClient = new();
        SocialOperation operation = new(sessions, guard, errors);
        FakeInvitationClient invitationClient = new();
        LobbyContext lobbyContext = new(sessions, ui, new MatchViewModel(text))
        {
            InvitePicker = new LobbyInvitePicker(invitationClient, operation, text)
        };
        FakeChatClient chat = new();
        LobbyViewModel lobby = new(lobbyClient, chat, lobbyContext);
        LobbyInvitationsViewModel invitations = new(
            invitationClient,
            operation,
            new LobbyInvitationContext(lobby, text));
        return new TestContext
        {
            PlayerSession = sessions,
            Navigator = navigator,
            LobbyClient = lobbyClient,
            Lobby = lobby,
            Chat = chat,
            Play = new PlayViewModel(new SocialNavigationContext(sessions,
                ui), lobby, lobbyClient),
            InvitationClient = invitationClient,
            Invitations = invitations
        };
    }

    private sealed class TestContext
    {
        public required PlayerSession PlayerSession { get; init; }
        public required Navigator Navigator { get; init; }
        public required PlayViewModel Play { get; init; }
        public required LobbyViewModel Lobby { get; init; }
        public required FakeChatClient Chat { get; init; }
        public required FakeLobbyClient LobbyClient { get; init; }
        public required FakeInvitationClient InvitationClient { get; init; }
        public required LobbyInvitationsViewModel Invitations { get; init; }
    }

    private sealed class FakeLocalizer : ITextLocalizer
    {
        public string Get(string key)
        {
            return key switch
            {
                "ROOM_NOT_FOUND" => "No se encontró la sala.",
                "Lobby.JoinFailed" => "No se pudo entrar a la sala.",
                _ => key
            };
        }
    }

    private sealed class FakeTransportCleaner : ISessionTransportCleaner
    {
        public void DisconnectAll()
        {
        }
    }

    private sealed class FakeChatClient : IChatClient
    {
        public Func<string, ClientResult<bool>>? OnSend { get; set; }
        public int Sends { get; private set; }

        public ClientResult<bool> SendMatchMessage(MatchChatRequest request)
        {
            throw new NotSupportedException();
        }

        public ClientResult<bool> SendMessage(string lobbyCode, string text, string sessionToken)
        {
            Sends++;
            return OnSend?.Invoke(text) ?? ClientResult<bool>.Success(true);
        }
    }

    private sealed class FakeLobbyClient : ILobbyClient
    {
        public int Creations { get; private set; }
        public List<LobbySummary> PublicRooms { get; set; } = [];
        public int PublicReads { get; private set; }
        public Func<string, bool, LobbyPreparation>? OnReady { get; set; }
        public int Joins { get; private set; }
        public Func<bool, int, string>? OnCreate { get; set; }
        public Exception? JoinFailure { get; set; }
        public Func<string, LobbyAdmission>? OnJoin { get; set; }
        public event EventHandler<LobbyMember>? PlayerJoined
        {
            add
            {
            }
            remove
            {
            }
        }
        public event EventHandler<Guid>? PlayerLeft
        {
            add
            {
            }
            remove
            {
            }
        }
        public event EventHandler<LobbyChatMessage>? MessageReceived
        {
            add
            {
            }
            remove
            {
            }
        }
        public event EventHandler<LobbyPreparation>? PreparationChanged
        {
            add
            {
            }
            remove
            {
            }
        }
        public event EventHandler<MatchBoardChanged>? MatchBoardUpdated
        {
            add
            {
            }
            remove
            {
            }
        }
        public event EventHandler? ConnectionLost
        {
            add
            {
            }
            remove
            {
            }
        }

        public event EventHandler? StateInvalidated
        {
            add
            {
            }
            remove
            {
            }
        }

        public DirectoryPage<LobbySummary, PublicLobbiesCursor> GetPublicLobbiesPage(
            DirectoryPageRequest<PublicLobbiesCursor> request, string sessionToken)
        {
            PublicReads++;
            return new() { Items = PublicRooms };
        }

        public LobbyAdmission ReconnectMatch(MatchPresenceRequest request)
        {
            throw new NotSupportedException();
        }

        public MatchActionReceipt ConfirmMatchPresence(MatchPresenceRequest request)
        {
            throw new NotSupportedException();
        }

        public string CreateLobby(bool isPublic, int maxPlayers, string sessionToken)
        {
            Creations++;
            return OnCreate?.Invoke(isPublic, maxPlayers) ?? "AAAAAA";
        }

        public LobbyAdmission JoinLobby(string lobbyCode, string sessionToken)
        {
            Joins++;
            if (JoinFailure is not null)
            {
                throw JoinFailure;
            }
            return OnJoin?.Invoke(lobbyCode) ?? new LobbyAdmission { LobbyCode = lobbyCode,
                HostPlayerId = Guid.NewGuid() };
        }

        public LobbyPreparation? GetCurrentLobby(string sessionToken)
        {
            return null;
        }

        public MatchActionReceipt VoteToExpelMatchPlayer(MatchExpulsionVoteRequest request)
        {
            throw new NotSupportedException();
        }

        public bool LeaveMatch(MatchLeaveRequest request)
        {
            throw new NotSupportedException();
        }

        public MatchActionReceipt RecycleMatchModule(MatchRecycleRequest request)
        {
            throw new NotSupportedException();
        }

        public MatchActionReceipt UseMatchInversion(MatchInversionRequest request)
        {
            throw new NotSupportedException();
        }

        public MatchActionReceipt UseMatchMasterPlan(MatchMasterPlanRequest request)
        {
            throw new NotSupportedException();
        }

        public MatchActionReceipt DismantleMatchTower(MatchDismantleRequest request)
        {
            throw new NotSupportedException();
        }

        public MatchActionReceipt PlaceMatchCard(MatchPlaceRequest request)
        {
            throw new NotSupportedException();
        }

        public MatchPrivateHand GetMatchPrivateHand(string lobbyCode, string sessionToken)
        {
            throw new NotSupportedException();
        }

        public MatchSyncUpdate GetMatchUpdate(MatchSyncRequest request)
        {
            throw new NotSupportedException();
        }

        public LobbyPreparation GetPreparation(string lobbyCode, string sessionToken)
        {
            return new LobbyPreparation { LobbyCode = lobbyCode };
        }

        public LobbyPreparation SetReady(string lobbyCode, bool isReady, string sessionToken)
        {
            return OnReady?.Invoke(lobbyCode, isReady) ?? GetPreparation(lobbyCode, sessionToken);
        }

        public LobbyPreparation StartMatch(string lobbyCode, string sessionToken)
        {
            return GetPreparation(lobbyCode, sessionToken);
        }

        public bool LeaveLobby(string lobbyCode, string sessionToken)
        {
            return true;
        }

        public List<LobbySummary> GetPublicLobbies()
        {
            return new();
        }

        public void ReplayPendingEvents()
        {
        }
        public void Disconnect()
        {
        }
        public void Dispose()
        {
        }
    }

    private sealed class FakeInvitationClient : ILobbyInvitationClient
    {
        public Func<ClientResult<bool>>? OnDecline { get; set; }
        public Func<ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>>? OnRead { get; set; }
        public Func<string, List<Guid>, ClientResult<List<Guid>>>? OnSend { get; set; }
        public List<FriendEntry> Invitable { get; set; } = [];
        public int Sends { get; private set; }
        public int Refreshes { get; private set; }

        public ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>> GetInvitableFriendsPage(
            DirectoryPageRequest<PlayerDirectoryCursor> request, string lobbyCode, string sessionToken)
        {
            return OnRead?.Invoke() ?? ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(
                new DirectoryPage<FriendEntry, PlayerDirectoryCursor> { Items = Invitable });
        }

        public ClientResult<DirectoryPage<LobbyInvitationEntry, LobbyInvitationCursor>> GetPendingLobbyInvitationsPage(
            DirectoryPageRequest<LobbyInvitationCursor> request, string sessionToken)
        {
            Refreshes++;
            return ClientResult<DirectoryPage<LobbyInvitationEntry, LobbyInvitationCursor>>.Success(new());
        }

        public ClientResult<List<FriendEntry>> GetInvitableFriends(string lobbyCode, string sessionToken)
        {
            return ClientResult<List<FriendEntry>>.Success(new());
        }

        public ClientResult<List<Guid>> SendLobbyInvitations(
            string lobbyCode,
            List<Guid> targetIds,
            string sessionToken)
        {
            Sends++;
            return OnSend?.Invoke(lobbyCode, targetIds) ?? ClientResult<List<Guid>>.Success(new());
        }

        public ClientResult<List<LobbyInvitationEntry>> GetPendingLobbyInvitations(string sessionToken)
        {
            return ClientResult<List<LobbyInvitationEntry>>.Success(new());
        }

        public ClientResult<bool> DeclineLobbyInvitation(string lobbyCode, string sessionToken)
        {
            return OnDecline?.Invoke() ?? ClientResult<bool>.Success(true);
        }
    }
}

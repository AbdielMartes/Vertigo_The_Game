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
    public async Task AcceptInvitation_StaleResponse_ConfirmsWait()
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

        var pending = test.Invitations.AcceptInvitationAsync("AAAAAA");

        bool reached = started.Wait(TimeSpan.FromSeconds(5));
        release.Set();
        await pending;

        Assert.True(reached);
    }

    [Fact]
    public async Task AcceptInvitation_StaleResponse_RejectsResult()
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
        _ = started.Wait(TimeSpan.FromSeconds(5));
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
    }

    [Fact]
    public async Task AcceptInvitation_StaleResponse_HasOnePendingInvitations()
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
        _ = started.Wait(TimeSpan.FromSeconds(5));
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
        _ = await pending;

        Assert.Single(test.Invitations.PendingInvitations);
    }

    [Fact]
    public async Task AcceptInvitation_StaleResponse_MatchesCurrentPage()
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
        _ = started.Wait(TimeSpan.FromSeconds(5));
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
        _ = await pending;

        Assert.Equal(NavigationPage.Social, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task AcceptInvitation_NavigationClosesView_MatchesPending()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Social);
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "AAAAAA" });
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        test.LobbyClient.OnJoin = _ =>
        {
            entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("Test synchronization timed out.");
            }
            return new LobbyAdmission { LobbyCode = "AAAAAA" };
        };
        Task<bool> pending = test.Invitations.AcceptInvitationAsync("AAAAAA");
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

            test.Invitations.Reset();
            test.Navigator.NavigateTo(NavigationPage.Home);
        }
        finally
        {
            release.Set();
        }

        Assert.False(await pending);
    }

    [Fact]
    public async Task AcceptInvitation_NavigationClosesView_MatchesCurrentPage()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Social);
        test.Invitations.PendingInvitations.Add(new LobbyInvitationEntry { LobbyCode = "AAAAAA" });
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        test.LobbyClient.OnJoin = _ =>
        {
            entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("Test synchronization timed out.");
            }
            return new LobbyAdmission { LobbyCode = "AAAAAA" };
        };
        Task<bool> pending = test.Invitations.AcceptInvitationAsync("AAAAAA");
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

            test.Invitations.Reset();
            test.Navigator.NavigateTo(NavigationPage.Home);
        }
        finally
        {
            release.Set();
        }

        _ = await pending;

        Assert.Equal(NavigationPage.Home, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task DeclineInvitation_NewSessionDuringMutation_RejectsCanExecute()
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
        _ = test.Invitations.DeclineCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(deadline);
        try
        {
            Assert.False(test.Invitations.DeclineCommand.CanExecute(null));
        }
        finally
        {
            release.Set();
        }
    }

    [Fact]
    public async Task DeclineInvitation_NewSessionDuringMutation_RejectsIsBusy()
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
            _ = test.Invitations.DeclineCommand.CanExecute(null);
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
    }

    [Fact]
    public async Task DeclineInvitation_NewSessionDuringMutation_MatchesCalls()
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
            _ = test.Invitations.DeclineCommand.CanExecute(null);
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

        Assert.Equal(1, calls);
    }

    [Fact]
    public async Task DeclineInvitation_NewSessionDuringMutation_MatchesRefreshes()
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
            _ = test.Invitations.DeclineCommand.CanExecute(null);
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

        Assert.Equal(0, test.InvitationClient.Refreshes);
    }

    [Fact]
    public async Task DeclineInvitation_NewSessionDuringMutation_MatchesLobbyCode()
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
            _ = test.Invitations.DeclineCommand.CanExecute(null);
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

        Assert.Equal("BBBBBB", test.Invitations.PendingInvitations.First().LobbyCode);
    }

    [Fact]
    public async Task DeclineInvitation_NewSessionDuringMutation_HasOnePendingInvitations()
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
            _ = test.Invitations.DeclineCommand.CanExecute(null);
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

        Assert.Single(test.Invitations.PendingInvitations);
    }

    [Fact]
    public async Task Play_AccountChanged_ConfirmsCanCreateLobby()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.OnNavigatedTo();

        Assert.True(test.Play.CanCreateLobby);
    }

    [Fact]
    public async Task Play_AccountChanged_RejectsShowCreationNotice()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.OnNavigatedTo();

        Assert.False(test.Play.IsCreationNoticeVisible);
    }

    [Fact]
    public async Task Play_AccountChanged_ConfirmsCanExecute()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.OnNavigatedTo();

        Assert.True(test.Play.CreateCommand.CanExecute(null));
    }

    [Fact]
    public async Task Play_AccountChanged_RejectsCanCreateLobby()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.OnNavigatedTo();
        _ = test.Play.CreateCommand.CanExecute(null);

        test.Play.OnNavigatedFrom();
        test.PlayerSession.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "guest", Token = "guest-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1), IsGuest = true
        });
        test.Play.OnNavigatedTo();

        Assert.False(test.Play.CanCreateLobby);
    }

    [Fact]
    public async Task Play_AccountChanged_ConfirmsShowCreationNotice()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.OnNavigatedTo();
        _ = test.Play.CreateCommand.CanExecute(null);

        test.Play.OnNavigatedFrom();
        test.PlayerSession.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "guest", Token = "guest-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1), IsGuest = true
        });
        test.Play.OnNavigatedTo();

        Assert.True(test.Play.IsCreationNoticeVisible);
    }

    [Fact]
    public async Task Play_AccountChanged_RejectsCanExecute()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.OnNavigatedTo();
        _ = test.Play.CreateCommand.CanExecute(null);

        test.Play.OnNavigatedFrom();
        test.PlayerSession.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "guest", Token = "guest-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1), IsGuest = true
        });
        test.Play.OnNavigatedTo();

        Assert.False(test.Play.CreateCommand.CanExecute(null));
    }

    [Fact]
    public async Task Play_AccountChanged_MatchesCreations()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.OnNavigatedTo();
        _ = test.Play.CreateCommand.CanExecute(null);

        test.Play.OnNavigatedFrom();
        test.PlayerSession.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "guest", Token = "guest-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1), IsGuest = true
        });
        test.Play.OnNavigatedTo();
        _ = test.Play.CreateCommand.CanExecute(null);
        await test.Play.CreateCommand.ExecuteAsync(null);

        Assert.Equal(0, test.LobbyClient.Creations);
    }

    [Fact]
    public async Task Play_AccountChanged_MatchesJoins()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.OnNavigatedTo();
        _ = test.Play.CreateCommand.CanExecute(null);

        test.Play.OnNavigatedFrom();
        test.PlayerSession.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "guest", Token = "guest-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1), IsGuest = true
        });
        test.Play.OnNavigatedTo();
        _ = test.Play.CreateCommand.CanExecute(null);
        await test.Play.CreateCommand.ExecuteAsync(null);

        test.Play.LobbyCode = "ABC234";
        await test.Play.JoinCodeCommand.ExecuteAsync(null);

        Assert.Equal(1, test.LobbyClient.Joins);
    }

    [Fact]
    public async Task Play_AccountChanged_MatchesCurrentPage()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.OnNavigatedTo();
        _ = test.Play.CreateCommand.CanExecute(null);

        test.Play.OnNavigatedFrom();
        test.PlayerSession.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "guest", Token = "guest-token",
            ExpiresAt = DateTime.UtcNow.AddHours(1), IsGuest = true
        });
        test.Play.OnNavigatedTo();
        _ = test.Play.CreateCommand.CanExecute(null);
        await test.Play.CreateCommand.ExecuteAsync(null);

        test.Play.LobbyCode = "ABC234";
        await test.Play.JoinCodeCommand.ExecuteAsync(null);

        Assert.Equal(NavigationPage.Lobby, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task Play_CreatingRoom_RejectsSentPublic()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        bool? sentPublic = null;
        int? sentCapacity = null;
        test.LobbyClient.OnCreate = (isPublic, capacity) =>
        {
            entered.TrySetResult();
            sentPublic = isPublic;
            sentCapacity = capacity;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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

        Assert.False(sentPublic);
    }

    [Fact]
    public async Task Play_CreatingRoom_MatchesSentCapacity()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        bool? sentPublic = null;
        int? sentCapacity = null;
        test.LobbyClient.OnCreate = (isPublic, capacity) =>
        {
            entered.TrySetResult();
            sentPublic = isPublic;
            sentCapacity = capacity;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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

        Assert.Equal(5, sentCapacity);
    }

    [Fact]
    public async Task Play_CreatingRoom_MatchesCreations()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        bool? sentPublic = null;
        int? sentCapacity = null;
        test.LobbyClient.OnCreate = (isPublic, capacity) =>
        {
            entered.TrySetResult();
            sentPublic = isPublic;
            sentCapacity = capacity;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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
    }

    [Fact]
    public async Task Play_CreatingRoom_MatchesJoins()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        bool? sentPublic = null;
        int? sentCapacity = null;
        test.LobbyClient.OnCreate = (isPublic, capacity) =>
        {
            entered.TrySetResult();
            sentPublic = isPublic;
            sentCapacity = capacity;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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

        Assert.Equal(0, test.LobbyClient.Joins);
    }

    [Fact]
    public async Task Play_CreatingRoom_MatchesCurrentPage()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        bool? sentPublic = null;
        int? sentCapacity = null;
        test.LobbyClient.OnCreate = (isPublic, capacity) =>
        {
            entered.TrySetResult();
            sentPublic = isPublic;
            sentCapacity = capacity;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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

        Assert.Equal(NavigationPage.Lobby, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task Play_CreatingRoom_MatchesFreePlaces()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        bool? sentPublic = null;
        int? sentCapacity = null;
        test.LobbyClient.OnCreate = (isPublic, capacity) =>
        {
            entered.TrySetResult();
            sentPublic = isPublic;
            sentCapacity = capacity;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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

        Assert.Equal(4, test.Lobby.FreePlaces);
    }

    [Fact]
    public async Task Play_JoiningRoom_MatchesSentCode()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.LobbyClient.OnJoin = code =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return new LobbyAdmission { LobbyCode = code, MaxPlayers = 6, IsPublic = true };
        };
        test.Play.LobbyCode = "abc234";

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

        Assert.Equal("ABC234", sentCode);
    }

    [Fact]
    public async Task Play_JoiningRoom_MatchesJoins()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.LobbyClient.OnJoin = code =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return new LobbyAdmission { LobbyCode = code, MaxPlayers = 6, IsPublic = true };
        };
        test.Play.LobbyCode = "abc234";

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
    }

    [Fact]
    public async Task Play_JoiningRoom_MatchesCurrentPage()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.LobbyClient.OnJoin = code =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return new LobbyAdmission { LobbyCode = code, MaxPlayers = 6, IsPublic = true };
        };
        test.Play.LobbyCode = "abc234";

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

        Assert.Equal(NavigationPage.Home, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task Play_JoiningRoom_LeavesEmptyLobbyCode()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.LobbyClient.OnJoin = code =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return new LobbyAdmission { LobbyCode = code, MaxPlayers = 6, IsPublic = true };
        };
        test.Play.LobbyCode = "abc234";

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

        Assert.Empty(test.Lobby.LobbyCode);
    }

    [Theory]
    [InlineData("ABC2345")]
    [InlineData(" ABC234 ")]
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
    [InlineData(" ABC234 ", "Play.CodeLength")]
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
    [InlineData(" ABC234 ")]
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
    [InlineData("accepted")]
    [InlineData("duplicate")]
    [InlineData("full")]
    [InlineData("timeout")]
    public async Task InvitePicker_ServerReply_HasOneItems(string outcome)
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        List<Guid> sentTo = [];
        test.InvitationClient.OnSend = (_, targets) =>
        {
            sentTo.AddRange(targets);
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
    }

    [Theory]
    [InlineData("accepted")]
    [InlineData("duplicate")]
    [InlineData("full")]
    [InlineData("timeout")]
    public async Task InvitePicker_ServerReply_MatchesSentTo(string outcome)
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        List<Guid> sentTo = [];
        test.InvitationClient.OnSend = (_, targets) =>
        {
            sentTo.AddRange(targets);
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

        await picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());

        Assert.Equal(new[] { friend.PlayerId }, sentTo);
    }

    [Theory]
    [InlineData("accepted", "Lobby.InviteSent")]
    [InlineData("duplicate", "")]
    [InlineData("full", "")]
    [InlineData("timeout", "")]
    public async Task InvitePicker_ServerReply_MatchesConfirmation(string outcome, string confirmation)
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        List<Guid> sentTo = [];
        test.InvitationClient.OnSend = (_, targets) =>
        {
            sentTo.AddRange(targets);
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

        await picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());

        Assert.Equal(confirmation, picker.Confirmation);
    }

    [Theory]
    [InlineData("accepted", "")]
    [InlineData("duplicate", "Lobby.InviteUnavailable")]
    [InlineData("full", ServiceMessageKeys.LobbyFull)]
    [InlineData("timeout", "Error.Timeout")]
    public async Task InvitePicker_ServerReply_MatchesErrorMessage(string outcome, string error)
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        List<Guid> sentTo = [];
        test.InvitationClient.OnSend = (_, targets) =>
        {
            sentTo.AddRange(targets);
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

        await picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());

        Assert.Equal(error, picker.ErrorMessage);
    }

    [Theory]
    [InlineData("accepted")]
    [InlineData("duplicate")]
    [InlineData("full")]
    [InlineData("timeout")]
    public async Task InvitePicker_ServerReply_RejectsIsBusy(string outcome)
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        List<Guid> sentTo = [];
        test.InvitationClient.OnSend = (_, targets) =>
        {
            sentTo.AddRange(targets);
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

        await picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());

        Assert.False(picker.IsBusy);
    }

    [Theory]
    [InlineData("accepted")]
    [InlineData("duplicate")]
    [InlineData("full")]
    [InlineData("timeout")]
    public async Task InvitePicker_ServerReply_MatchesSends(string outcome)
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        List<Guid> sentTo = [];
        test.InvitationClient.OnSend = (_, targets) =>
        {
            sentTo.AddRange(targets);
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

        await picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());

        Assert.Equal(1, test.InvitationClient.Sends);
    }

    [Theory]
    [InlineData("accepted")]
    [InlineData("duplicate")]
    [InlineData("full")]
    public async Task InvitePicker_ServerReply_MatchesIsEmpty(string outcome)
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        List<Guid> sentTo = [];
        test.InvitationClient.OnSend = (_, targets) =>
        {
            sentTo.AddRange(targets);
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

        await picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());

        Assert.Equal(outcome != "timeout", picker.IsEmpty);
    }

    [Fact]
    public async Task InvitePicker_LostReply_MatchesConfirmation()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        test.InvitationClient.OnSend = (_, _) =>
        {
            test.InvitationClient.Invitable =
            [
                new FriendEntry
                {
                    PlayerId = friend.PlayerId, Username = friend.Username,
                    InvitationAvailableAt = DateTimeOffset.MaxValue
                }
            ];
            return ClientResult<List<Guid>>.TechnicalFailure(FailureKind.Timeout);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);

        await picker.InviteCommand.ExecuteAsync(friend);

        Assert.Equal("Lobby.InviteSent", picker.Confirmation);
    }

    [Fact]
    public async Task InvitePicker_LostReply_MatchesErrorMessage()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        test.InvitationClient.OnSend = (_, _) =>
        {
            test.InvitationClient.Invitable =
            [
                new FriendEntry
                {
                    PlayerId = friend.PlayerId, Username = friend.Username,
                    InvitationAvailableAt = DateTimeOffset.MaxValue
                }
            ];
            return ClientResult<List<Guid>>.TechnicalFailure(FailureKind.Timeout);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);

        await picker.InviteCommand.ExecuteAsync(friend);

        Assert.Equal(string.Empty, picker.ErrorMessage);
    }

    [Fact]
    public async Task InvitePicker_LostReply_MatchesSends()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        test.InvitationClient.OnSend = (_, _) =>
        {
            test.InvitationClient.Invitable =
            [
                new FriendEntry
                {
                    PlayerId = friend.PlayerId, Username = friend.Username,
                    InvitationAvailableAt = DateTimeOffset.MaxValue
                }
            ];
            return ClientResult<List<Guid>>.TechnicalFailure(FailureKind.Timeout);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);

        await picker.InviteCommand.ExecuteAsync(friend);

        Assert.Equal(1, test.InvitationClient.Sends);
    }

    [Fact]
    public async Task InvitePicker_LoadingAndFailedLoad_ConfirmsIsLoading()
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
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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
            _ = picker.ToggleCommand.CanExecute(null);
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await opening;
        test.InvitationClient.OnRead = () => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>
            .TechnicalFailure(FailureKind.Timeout);
        await picker.ToggleCommand.ExecuteAsync(null);
        test.InvitationClient.OnRead = null;
        await picker.RefreshCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task InvitePicker_LoadingAndFailedLoad_ConfirmsCanExecute()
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
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(new()
            {
                Items = [late]
            });
        };
        Task opening = picker.ToggleCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

            Assert.True(picker.ToggleCommand.CanExecute(null));
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await opening;
        test.InvitationClient.OnRead = () => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>
            .TechnicalFailure(FailureKind.Timeout);
        await picker.ToggleCommand.ExecuteAsync(null);
        test.InvitationClient.OnRead = null;
        await picker.RefreshCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task InvitePicker_LoadingAndFailedLoad_RejectsIsOpen()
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
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(new()
            {
                Items = [late]
            });
        };
        Task opening = picker.ToggleCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _ = picker.ToggleCommand.CanExecute(null);
            await picker.ToggleCommand.ExecuteAsync(null);

            Assert.False(picker.IsOpen);
        }
        finally
        {
            release.Set();
        }

        await opening;
        test.InvitationClient.OnRead = () => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>
            .TechnicalFailure(FailureKind.Timeout);
        await picker.ToggleCommand.ExecuteAsync(null);
        test.InvitationClient.OnRead = null;
        await picker.RefreshCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task InvitePicker_LoadingAndFailedLoad_LeavesEmptyItems()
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
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(new()
            {
                Items = [late]
            });
        };
        Task opening = picker.ToggleCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _ = picker.ToggleCommand.CanExecute(null);
            await picker.ToggleCommand.ExecuteAsync(null);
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
        test.InvitationClient.OnRead = null;
        await picker.RefreshCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task InvitePicker_LoadingAndFailedLoad_MatchesError()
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
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(new()
            {
                Items = [late]
            });
        };
        Task opening = picker.ToggleCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _ = picker.ToggleCommand.CanExecute(null);
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await opening;
        test.InvitationClient.OnRead = () => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>
            .TechnicalFailure(FailureKind.Timeout);
        await picker.ToggleCommand.ExecuteAsync(null);

        Assert.Equal("Error.Timeout", picker.Page.Error);
        test.InvitationClient.OnRead = null;
        await picker.RefreshCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task InvitePicker_LoadingAndFailedLoad_RejectsIsEmpty()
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
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(new()
            {
                Items = [late]
            });
        };
        Task opening = picker.ToggleCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _ = picker.ToggleCommand.CanExecute(null);
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await opening;
        test.InvitationClient.OnRead = () => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>
            .TechnicalFailure(FailureKind.Timeout);
        await picker.ToggleCommand.ExecuteAsync(null);

        Assert.False(picker.IsEmpty);
        test.InvitationClient.OnRead = null;
        await picker.RefreshCommand.ExecuteAsync(null);
    }

    [Fact]
    public async Task InvitePicker_LoadingAndFailedLoad_ConfirmsIsEmpty()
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
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(new()
            {
                Items = [late]
            });
        };
        Task opening = picker.ToggleCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _ = picker.ToggleCommand.CanExecute(null);
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await opening;
        test.InvitationClient.OnRead = () => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>
            .TechnicalFailure(FailureKind.Timeout);
        await picker.ToggleCommand.ExecuteAsync(null);
        test.InvitationClient.OnRead = null;
        await picker.RefreshCommand.ExecuteAsync(null);

        Assert.True(picker.IsEmpty);
    }

    [Fact]
    public async Task InvitePicker_LoadingAndFailedLoad_ConfirmsCanInvite()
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
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(new()
            {
                Items = [late]
            });
        };
        Task opening = picker.ToggleCommand.ExecuteAsync(null);
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
            _ = picker.ToggleCommand.CanExecute(null);
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await opening;
        test.InvitationClient.OnRead = () => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>
            .TechnicalFailure(FailureKind.Timeout);
        await picker.ToggleCommand.ExecuteAsync(null);
        test.InvitationClient.OnRead = null;
        await picker.RefreshCommand.ExecuteAsync(null);

        Assert.True(picker.CanInvite);
    }

    [Fact]
    public async Task InvitePicker_ConfirmedFriendReturnedAgain_MatchesConfirmation()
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
    }

    [Fact]
    public async Task InvitePicker_ConfirmedFriendReturnedAgain_RejectsCanExecute()
    {
        TestContext test = Create();
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "InterestedFriend" };
        test.InvitationClient.Invitable = [friend];
        test.InvitationClient.OnSend = (_, targets) => ClientResult<List<Guid>>.Success(targets);
        picker.SetRoom("AAAAAA");

        await picker.ToggleCommand.ExecuteAsync(null);
        await picker.InviteCommand.ExecuteAsync(friend);
        await picker.ToggleCommand.ExecuteAsync(null);
        await picker.ToggleCommand.ExecuteAsync(null);

        Assert.False(picker.InviteCommand.CanExecute(friend));
    }

    [Fact]
    public async Task InvitePicker_ConfirmedFriendReturnedAgain_MatchesSends()
    {
        TestContext test = Create();
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "InterestedFriend" };
        test.InvitationClient.Invitable = [friend];
        test.InvitationClient.OnSend = (_, targets) => ClientResult<List<Guid>>.Success(targets);
        picker.SetRoom("AAAAAA");

        await picker.ToggleCommand.ExecuteAsync(null);
        await picker.InviteCommand.ExecuteAsync(friend);
        await picker.ToggleCommand.ExecuteAsync(null);
        await picker.ToggleCommand.ExecuteAsync(null);

        _ = picker.InviteCommand.CanExecute(friend);
        await picker.InviteCommand.ExecuteAsync(friend);

        Assert.Equal(1, test.InvitationClient.Sends);
    }

    [Fact]
    public async Task InvitePicker_ChangingRoomsWhileSending_HasOneItems()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.InvitationClient.OnSend = (code, _) =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<List<Guid>>.Success([friend.PlayerId]);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);
        Task sending = picker.InviteCommand.ExecuteAsync(Assert.Single(picker.Page.Items));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            _ = picker.InviteCommand.CanExecute(friend);
            picker.SetRoom("BBBBBB");
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await sending;
    }

    [Fact]
    public async Task InvitePicker_ChangingRoomsWhileSending_RejectsCanExecute()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.InvitationClient.OnSend = (code, _) =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<List<Guid>>.Success([friend.PlayerId]);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);
        Task sending = picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());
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
    }

    [Fact]
    public async Task InvitePicker_ChangingRoomsWhileSending_MatchesSentCode()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.InvitationClient.OnSend = (code, _) =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<List<Guid>>.Success([friend.PlayerId]);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);
        Task sending = picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            _ = picker.InviteCommand.CanExecute(friend);
            picker.SetRoom("BBBBBB");
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await sending;

        Assert.Equal("AAAAAA", sentCode);
    }

    [Fact]
    public async Task InvitePicker_ChangingRoomsWhileSending_LeavesEmptyConfirmation()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.InvitationClient.OnSend = (code, _) =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<List<Guid>>.Success([friend.PlayerId]);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);
        Task sending = picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            _ = picker.InviteCommand.CanExecute(friend);
            picker.SetRoom("BBBBBB");
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await sending;

        Assert.Empty(picker.Confirmation);
    }

    [Fact]
    public async Task InvitePicker_ChangingRoomsWhileSending_LeavesEmptyErrorMessage()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.InvitationClient.OnSend = (code, _) =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<List<Guid>>.Success([friend.PlayerId]);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);
        Task sending = picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            _ = picker.InviteCommand.CanExecute(friend);
            picker.SetRoom("BBBBBB");
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await sending;

        Assert.Empty(picker.ErrorMessage);
    }

    [Fact]
    public async Task InvitePicker_ChangingRoomsWhileSending_RejectsIsBusy()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.InvitationClient.OnSend = (code, _) =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<List<Guid>>.Success([friend.PlayerId]);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);
        Task sending = picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            _ = picker.InviteCommand.CanExecute(friend);
            picker.SetRoom("BBBBBB");
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await sending;

        Assert.False(picker.IsBusy);
    }

    [Fact]
    public async Task InvitePicker_ChangingRoomsWhileSending_MatchesSends()
    {
        TestContext test = Create();
        FriendEntry friend = new() { PlayerId = Guid.NewGuid(), Username = "TowerFriend" };
        test.InvitationClient.Invitable = [friend];
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentCode = null;
        test.InvitationClient.OnSend = (code, _) =>
        {
            entered.TrySetResult();
            sentCode = code;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<List<Guid>>.Success([friend.PlayerId]);
        };
        LobbyInvitePicker picker = TestValue.Require(test.Lobby.InvitePicker);
        picker.SetRoom("AAAAAA");
        await picker.ToggleCommand.ExecuteAsync(null);
        Task sending = picker.InviteCommand.ExecuteAsync(picker.Page.Items.First());
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            _ = picker.InviteCommand.CanExecute(friend);
            picker.SetRoom("BBBBBB");
            await picker.ToggleCommand.ExecuteAsync(null);
        }
        finally
        {
            release.Set();
        }

        await sending;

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

    [Fact]
    public async Task RefreshPublic_InitiallyEmptyDirectory_ConfirmsEmptyState()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);

        await test.Play.RefreshPublicCommand.ExecuteAsync(null);

        Assert.True(test.Play.IsPublicListEmpty);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound)]
    [InlineData(ServiceErrorCodes.LobbyFull, ServiceMessageKeys.LobbyFull)]
    [InlineData(ServiceErrorCodes.LobbyAlreadyStarted, ServiceMessageKeys.LobbyAlreadyStarted)]
    public async Task Play_JoiningAStalePublicRoom_HasOnePublicLobbies(string code, string key)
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
    }

    [Theory]
    [InlineData(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound)]
    [InlineData(ServiceErrorCodes.LobbyFull, ServiceMessageKeys.LobbyFull)]
    [InlineData(ServiceErrorCodes.LobbyAlreadyStarted, ServiceMessageKeys.LobbyAlreadyStarted)]
    public async Task Play_JoiningAStalePublicRoom_MatchesPublicReads(string code, string key)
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

        await test.Play.JoinPublicCommand.ExecuteAsync(test.Play.PublicLobbies.First());

        Assert.Equal(2, test.LobbyClient.PublicReads);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound)]
    [InlineData(ServiceErrorCodes.LobbyFull, ServiceMessageKeys.LobbyFull)]
    [InlineData(ServiceErrorCodes.LobbyAlreadyStarted, ServiceMessageKeys.LobbyAlreadyStarted)]
    public async Task Play_JoiningAStalePublicRoom_LeavesEmptyPublicLobbies(string code, string key)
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

        await test.Play.JoinPublicCommand.ExecuteAsync(test.Play.PublicLobbies.First());

        Assert.Empty(test.Play.PublicLobbies);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound)]
    [InlineData(ServiceErrorCodes.LobbyFull, ServiceMessageKeys.LobbyFull)]
    [InlineData(ServiceErrorCodes.LobbyAlreadyStarted, ServiceMessageKeys.LobbyAlreadyStarted)]
    public async Task Play_JoiningAStalePublicRoom_MatchesErrorMessage(string code, string key)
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

        await test.Play.JoinPublicCommand.ExecuteAsync(test.Play.PublicLobbies.First());

        Assert.Equal(new FakeLocalizer().Get(key), test.Play.ErrorMessage);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.LobbyNotFound, ServiceMessageKeys.LobbyNotFound)]
    [InlineData(ServiceErrorCodes.LobbyFull, ServiceMessageKeys.LobbyFull)]
    [InlineData(ServiceErrorCodes.LobbyAlreadyStarted, ServiceMessageKeys.LobbyAlreadyStarted)]
    public async Task Play_JoiningAStalePublicRoom_MatchesCurrentPage(string code, string key)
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

        await test.Play.JoinPublicCommand.ExecuteAsync(test.Play.PublicLobbies.First());
        _ = new FakeLocalizer().Get(key);

        Assert.Equal(NavigationPage.Play, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task Play_JoinReplyLost_MatchesExistingLobbyCode()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.LobbyCode = "ABC234";
        test.LobbyClient.OnJoin = code =>
        {
            test.LobbyClient.CurrentRoom = new LobbyPreparation { LobbyCode = code };
            throw new TimeoutException();
        };

        await test.Play.JoinCodeCommand.ExecuteAsync(null);

        Assert.Equal("ABC234", test.Play.ExistingLobbyCode);
    }

    [Fact]
    public async Task Play_JoinReplyLost_MatchesJoins()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.LobbyCode = "ABC234";
        test.LobbyClient.OnJoin = code =>
        {
            test.LobbyClient.CurrentRoom = new LobbyPreparation { LobbyCode = code };
            throw new TimeoutException();
        };

        await test.Play.JoinCodeCommand.ExecuteAsync(null);

        Assert.Equal(1, test.LobbyClient.Joins);
    }

    [Fact]
    public async Task Play_JoinReplyLost_MatchesCurrentPage()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.Play.LobbyCode = "ABC234";
        test.LobbyClient.OnJoin = code =>
        {
            test.LobbyClient.CurrentRoom = new LobbyPreparation { LobbyCode = code };
            throw new TimeoutException();
        };

        await test.Play.JoinCodeCommand.ExecuteAsync(null);

        Assert.Equal(NavigationPage.Play, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task Play_CreateReplyLost_MatchesExistingLobbyCode()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.LobbyClient.OnCreate = (_, _) =>
        {
            test.LobbyClient.CurrentRoom = new LobbyPreparation { LobbyCode = "ABC234" };
            throw new TimeoutException();
        };

        await test.Play.CreateCommand.ExecuteAsync(null);

        Assert.Equal("ABC234", test.Play.ExistingLobbyCode);
    }

    [Fact]
    public async Task Play_CreateReplyLost_MatchesCreations()
    {
        TestContext test = Create();
        test.Navigator.NavigateTo(NavigationPage.Play);
        test.LobbyClient.OnCreate = (_, _) =>
        {
            test.LobbyClient.CurrentRoom = new LobbyPreparation { LobbyCode = "ABC234" };
            throw new TimeoutException();
        };

        await test.Play.CreateCommand.ExecuteAsync(null);

        Assert.Equal(1, test.LobbyClient.Creations);
    }

    [Fact]
    public async Task Lobby_ReadyReplyLost_MatchesIsReady()
    {
        TestContext test = Create();
        const string Code = "ABC234";
        Guid player = test.PlayerSession.PlayerId.GetValueOrDefault();
        await test.Lobby.JoinAsync(Code);
        test.LobbyClient.OnReady = (_, _) =>
        {
            test.LobbyClient.Preparation = new LobbyPreparation
            {
                LobbyCode = Code, HostPlayerId = player, ReadyPlayerIds = [player], Revision = 2
            };
            throw new TimeoutException();
        };

        await test.Lobby.ToggleReadyCommand.ExecuteAsync(null);

        Assert.True(test.Lobby.IsReady);
    }

    [Fact]
    public async Task Lobby_ReadyReplyLost_MatchesReadyRequests()
    {
        TestContext test = Create();
        const string Code = "ABC234";
        Guid player = test.PlayerSession.PlayerId.GetValueOrDefault();
        await test.Lobby.JoinAsync(Code);
        test.LobbyClient.OnReady = (_, _) =>
        {
            test.LobbyClient.Preparation = new LobbyPreparation
            {
                LobbyCode = Code, HostPlayerId = player, ReadyPlayerIds = [player], Revision = 2
            };
            throw new TimeoutException();
        };

        await test.Lobby.ToggleReadyCommand.ExecuteAsync(null);

        Assert.Equal(1, test.LobbyClient.ReadyRequests);
    }

    [Fact]
    public async Task Lobby_StartReplyLost_MatchesCurrentPage()
    {
        TestContext test = Create();
        const string Code = "ABC234";
        Guid host = test.PlayerSession.PlayerId.GetValueOrDefault();
        Guid peer = Guid.NewGuid();
        test.LobbyClient.OnJoin = _ => new LobbyAdmission
        {
            LobbyCode = Code, HostPlayerId = host, ExistingMembers = [new LobbyMember { PlayerId = peer }]
        };
        test.LobbyClient.Preparation = new LobbyPreparation
        {
            LobbyCode = Code, HostPlayerId = host, ReadyPlayerIds = [host, peer], Revision = 1
        };
        await test.Lobby.JoinAsync(Code);
        test.LobbyClient.OnStart = _ =>
        {
            test.LobbyClient.Preparation = new LobbyPreparation
            {
                LobbyCode = Code, HostPlayerId = host, IsInGame = true, MatchId = Guid.NewGuid(), Revision = 2
            };
            throw new TimeoutException();
        };

        await test.Lobby.StartMatchCommand.ExecuteAsync(null);

        Assert.Equal(NavigationPage.Match, test.Navigator.CurrentPage);
    }

    [Fact]
    public async Task Lobby_StartReplyLost_MatchesStartRequests()
    {
        TestContext test = Create();
        const string Code = "ABC234";
        Guid host = test.PlayerSession.PlayerId.GetValueOrDefault();
        Guid peer = Guid.NewGuid();
        test.LobbyClient.OnJoin = _ => new LobbyAdmission
        {
            LobbyCode = Code, HostPlayerId = host, ExistingMembers = [new LobbyMember { PlayerId = peer }]
        };
        test.LobbyClient.Preparation = new LobbyPreparation
        {
            LobbyCode = Code, HostPlayerId = host, ReadyPlayerIds = [host, peer], Revision = 1
        };
        await test.Lobby.JoinAsync(Code);
        test.LobbyClient.OnStart = _ =>
        {
            test.LobbyClient.Preparation = new LobbyPreparation
            {
                LobbyCode = Code, HostPlayerId = host, IsInGame = true, MatchId = Guid.NewGuid(), Revision = 2
            };
            throw new TimeoutException();
        };

        await test.Lobby.StartMatchCommand.ExecuteAsync(null);

        Assert.Equal(1, test.LobbyClient.StartRequests);
    }

    [Fact]
    public async Task Lobby_ChatReplyLost_MatchesMessageText()
    {
        TestContext test = Create();
        await test.Lobby.JoinAsync("ABC234");
        test.Lobby.MessageText = "Hello";
        test.Chat.OnSend = _ => ClientResult<bool>.TechnicalFailure(FailureKind.Timeout);

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal("Hello", test.Lobby.MessageText);
    }

    [Fact]
    public async Task Lobby_ChatReplyLost_MatchesChatStatus()
    {
        TestContext test = Create();
        await test.Lobby.JoinAsync("ABC234");
        test.Lobby.MessageText = "Hello";
        test.Chat.OnSend = _ => ClientResult<bool>.TechnicalFailure(FailureKind.Timeout);

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal("Lobby.ChatOutcomeUnknown", test.Lobby.ChatStatus);
    }

    [Fact]
    public async Task Lobby_ChatReplyLost_MatchesSends()
    {
        TestContext test = Create();
        await test.Lobby.JoinAsync("ABC234");
        test.Lobby.MessageText = "Hello";
        test.Chat.OnSend = _ => ClientResult<bool>.TechnicalFailure(FailureKind.Timeout);

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal(1, test.Chat.Sends);
    }

    [Fact]
    public async Task Lobby_ReadyState_ConfirmsIsReady()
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
    }

    [Fact]
    public async Task Lobby_ReadyState_RejectsCanStart()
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

        Assert.False(test.Lobby.CanStart);
    }

    [Fact]
    public async Task Lobby_ReadyState_ConfirmsCanStart()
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

        test.LobbyClient.OnReady = (_, _) => new LobbyPreparation
        {
            LobbyCode = test.Lobby.LobbyCode, HostPlayerId = self, Revision = 2, ReadyPlayerIds = [self, guest]
        };
        await test.Lobby.ToggleReadyCommand.ExecuteAsync(null);

        Assert.True(test.Lobby.CanStart);
    }

    [Fact]
    public async Task Lobby_ReadyState_ExcludesMemberRows()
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

        test.LobbyClient.OnReady = (_, _) => new LobbyPreparation
        {
            LobbyCode = test.Lobby.LobbyCode, HostPlayerId = self, Revision = 2, ReadyPlayerIds = [self, guest]
        };
        await test.Lobby.ToggleReadyCommand.ExecuteAsync(null);

        Assert.DoesNotContain(test.Lobby.MemberRows, row => !(row.IsReady));
    }

    [Fact]
    public async Task Lobby_ConcurrentChatAndLaterDraft_MatchesChatStatus()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentText = null;
        test.Chat.OnSend = text =>
        {
            entered.TrySetResult();
            sentText = text;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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
    }

    [Fact]
    public async Task Lobby_ConcurrentChatAndLaterDraft_MatchesSentText()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentText = null;
        test.Chat.OnSend = text =>
        {
            entered.TrySetResult();
            sentText = text;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<bool>.Success(true);
        };
        test.Lobby.MessageText = "  Man\u0303ana  voy. ";
        Task sending = test.Lobby.SendMessageCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await test.Lobby.SendMessageCommand.ExecuteAsync(null);
            test.Lobby.MessageText = "Nueva torre";
        }
        finally
        {
            release.Set();
        }

        await sending;

        Assert.Equal("Mañana  voy.", sentText);
    }

    [Fact]
    public async Task Lobby_ConcurrentChatAndLaterDraft_MatchesSends()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentText = null;
        test.Chat.OnSend = text =>
        {
            entered.TrySetResult();
            sentText = text;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<bool>.Success(true);
        };
        test.Lobby.MessageText = "  Man\u0303ana  voy. ";
        Task sending = test.Lobby.SendMessageCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await test.Lobby.SendMessageCommand.ExecuteAsync(null);
            test.Lobby.MessageText = "Nueva torre";
        }
        finally
        {
            release.Set();
        }

        await sending;

        Assert.Equal(1, test.Chat.Sends);
    }

    [Fact]
    public async Task Lobby_ConcurrentChatAndLaterDraft_MatchesMessageText()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentText = null;
        test.Chat.OnSend = text =>
        {
            entered.TrySetResult();
            sentText = text;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<bool>.Success(true);
        };
        test.Lobby.MessageText = "  Man\u0303ana  voy. ";
        Task sending = test.Lobby.SendMessageCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await test.Lobby.SendMessageCommand.ExecuteAsync(null);
            test.Lobby.MessageText = "Nueva torre";
        }
        finally
        {
            release.Set();
        }

        await sending;

        Assert.Equal("Nueva torre", test.Lobby.MessageText);
    }

    [Fact]
    public async Task Lobby_ConcurrentChatAndLaterDraft_LeavesEmptyChatStatus()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        string? sentText = null;
        test.Chat.OnSend = text =>
        {
            entered.TrySetResult();
            sentText = text;
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
            return ClientResult<bool>.Success(true);
        };
        test.Lobby.MessageText = "  Man\u0303ana  voy. ";
        Task sending = test.Lobby.SendMessageCommand.ExecuteAsync(null);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        try
        {
            await test.Lobby.SendMessageCommand.ExecuteAsync(null);
            test.Lobby.MessageText = "Nueva torre";
        }
        finally
        {
            release.Set();
        }

        await sending;

        Assert.Empty(test.Lobby.ChatStatus);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.ChatLanguageBlocked, ServiceMessageKeys.ChatLanguageBlocked)]
    [InlineData(ServiceErrorCodes.LobbyChatNotAllowed, ServiceMessageKeys.LobbyChatNotAllowed)]
    public async Task Lobby_RejectedChat_MatchesMessageText(string code, string key)
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Chat.OnSend = _ => ClientResult<bool>.BusinessFailure(code, key);
        test.Lobby.MessageText = "Un mensaje";

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal("Un mensaje", test.Lobby.MessageText);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.ChatLanguageBlocked, ServiceMessageKeys.ChatLanguageBlocked)]
    [InlineData(ServiceErrorCodes.LobbyChatNotAllowed, ServiceMessageKeys.LobbyChatNotAllowed)]
    public async Task Lobby_RejectedChat_MatchesChatStatus(string code, string key)
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Chat.OnSend = _ => ClientResult<bool>.BusinessFailure(code, key);
        test.Lobby.MessageText = "Un mensaje";

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal(key, test.Lobby.ChatStatus);
    }

    [Theory]
    [InlineData(ServiceErrorCodes.ChatLanguageBlocked, ServiceMessageKeys.ChatLanguageBlocked, true)]
    [InlineData(ServiceErrorCodes.LobbyChatNotAllowed, ServiceMessageKeys.LobbyChatNotAllowed, false)]
    public async Task Lobby_RejectedChat_MatchesAny(string code, string key, bool moderated)
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Chat.OnSend = _ => ClientResult<bool>.BusinessFailure(code, key);
        test.Lobby.MessageText = "Un mensaje";

        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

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
    public async Task Lobby_EmptyDraftAndSuccessfulSend_LeavesEmptyChatStatus()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));

        Assert.Empty(test.Lobby.ChatStatus);
    }

    [Fact]
    public async Task Lobby_EmptyDraftAndSuccessfulSend_RejectsCanExecute()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Lobby.MessageText = "   ";

        Assert.False(test.Lobby.SendMessageCommand.CanExecute(null));
    }

    [Fact]
    public async Task Lobby_EmptyDraftAndSuccessfulSend_LeavesEmptyLobbyChatStatus()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Lobby.MessageText = "   ";

        _ = test.Lobby.SendMessageCommand.CanExecute(null);
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Empty(test.Lobby.ChatStatus);
    }

    [Fact]
    public async Task Lobby_EmptyDraftAndSuccessfulSend_MatchesSends()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Lobby.MessageText = "   ";

        _ = test.Lobby.SendMessageCommand.CanExecute(null);
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal(0, test.Chat.Sends);
    }

    [Fact]
    public async Task Lobby_EmptyDraftAndSuccessfulSend_MatchesChatSends()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Lobby.MessageText = "   ";

        _ = test.Lobby.SendMessageCommand.CanExecute(null);
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        test.Lobby.MessageText = "Una jugada";
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal(1, test.Chat.Sends);
    }

    [Fact]
    public async Task Lobby_EmptyDraftAndSuccessfulSend_LeavesEmptyMessageText()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Lobby.MessageText = "   ";

        _ = test.Lobby.SendMessageCommand.CanExecute(null);
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        test.Lobby.MessageText = "Una jugada";
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Empty(test.Lobby.MessageText);
    }

    [Fact]
    public async Task Lobby_EmptyDraftAndSuccessfulSend_LeavesEmptyTestChatStatus()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Lobby.MessageText = "   ";

        _ = test.Lobby.SendMessageCommand.CanExecute(null);
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        test.Lobby.MessageText = "Una jugada";
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Empty(test.Lobby.ChatStatus);
    }

    [Fact]
    public async Task Lobby_EmptyDraftAndSuccessfulSend_MatchesChatLengthLabel()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        test.Lobby.MessageText = "   ";

        _ = test.Lobby.SendMessageCommand.CanExecute(null);
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        test.Lobby.MessageText = "Una jugada";
        await test.Lobby.SendMessageCommand.ExecuteAsync(null);

        Assert.Equal("0/30", test.Lobby.ChatLengthLabel);
    }

    [Fact]
    public async Task Lobby_LoggingOutDuringSend_MatchesMessageText()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        test.Chat.OnSend = _ =>
        {
            entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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
    }

    [Fact]
    public async Task Lobby_LoggingOutDuringSend_LeavesEmptyMessages()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        test.Chat.OnSend = _ =>
        {
            entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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

        Assert.Empty(test.Lobby.Messages);
    }

    [Fact]
    public async Task Lobby_LoggingOutDuringSend_LeavesEmptyChatStatus()
    {
        TestContext test = Create();
        await test.Lobby.CreateAsync((true, 2));
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        using ManualResetEventSlim release = new();
        test.Chat.OnSend = _ =>
        {
            entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not release the pending operation.");
            }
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
                ServiceMessageKeys.LobbyNotFound => "No se encontró la sala.",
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

    internal sealed class FakeChatClient : IChatClient
    {
        public Func<string, ClientResult<bool>>? OnSend { get; set; }
        public int Sends { get; private set; }
        public int MatchSends { get; private set; }

        public ClientResult<bool> SendMatchMessage(MatchChatRequest request)
        {
            MatchSends++;
            return OnSend?.Invoke(request.Text) ?? throw new NotSupportedException();
        }

        public ClientResult<bool> SendMessage(string lobbyCode, string text, string sessionToken)
        {
            Sends++;
            return OnSend?.Invoke(text) ?? ClientResult<bool>.Success(true);
        }
    }

    internal sealed class FakeLobbyClient : ILobbyClient
    {
        public int Creations { get; private set; }
        public List<LobbySummary> PublicRooms { get; set; } = [];
        public int PublicReads { get; private set; }
        public Func<string, bool, LobbyPreparation>? OnReady { get; set; }
        public int Joins { get; private set; }
        public Func<bool, int, string>? OnCreate { get; set; }
        public Exception? JoinFailure { get; set; }
        public Func<string, LobbyAdmission>? OnJoin { get; set; }
        public Func<string, LobbyAdmission>? OnRecover { get; set; }
        public Func<MatchPresenceRequest, LobbyAdmission>? OnReconnectMatch { get; set; }
        public Func<MatchLeaveRequest, bool>? OnLeaveMatch { get; set; }
        public Func<LobbyPreparation?>? OnReadMembership { get; set; }
        public Func<string, bool>? OnLeave { get; set; }
        public Func<MatchSyncRequest, MatchSyncUpdate>? OnReadMatch { get; set; }
        public Func<MatchPlaceRequest, MatchActionReceipt>? OnPlaceMatchCard { get; set; }
        public Func<MatchMasterPlanRequest, MatchActionReceipt>? OnUseMasterPlan { get; set; }
        public Func<MatchRecycleRequest, MatchActionReceipt>? OnRecycle { get; set; }
        public Func<MatchInversionRequest, MatchActionReceipt>? OnInversion { get; set; }
        public Func<MatchDismantleRequest, MatchActionReceipt>? OnDismantle { get; set; }
        public event EventHandler<LobbyMember>? PlayerJoined;
        public event EventHandler<Guid>? PlayerLeft;
        public event EventHandler<LobbyChatMessage>? MessageReceived
        {
            add
            {
            }
            remove
            {
            }
        }
        public event EventHandler<LobbyPreparation>? PreparationChanged;
        public event EventHandler<MatchBoardChanged>? MatchBoardUpdated;

        internal void NotifyPlayerJoined(LobbyMember member)
        {
            PlayerJoined?.Invoke(this, member);
        }

        internal void NotifyPlayerLeft(Guid playerId)
        {
            PlayerLeft?.Invoke(this, playerId);
        }

        internal void NotifyPreparation(LobbyPreparation preparation, object? sender = null)
        {
            PreparationChanged?.Invoke(sender ?? this, preparation);
        }

        public void NotifyMatchBoardChanged(MatchBoardChanged change)
        {
            MatchBoardUpdated?.Invoke(this, change);
        }
        public event EventHandler? ConnectionLost;

        public void NotifyConnectionLost(object? sender = null)
        {
            ConnectionLost?.Invoke(sender ?? this, EventArgs.Empty);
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
            return OnReconnectMatch?.Invoke(request) ?? throw new NotSupportedException();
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

        public LobbyAdmission RecoverLobby(string lobbyCode, string sessionToken)
        {
            return OnRecover?.Invoke(lobbyCode) ?? JoinLobby(lobbyCode, sessionToken);
        }

        internal LobbyPreparation? CurrentRoom { get; set; }
        internal LobbyPreparation? Preparation { get; set; }
        internal int ReadyRequests { get; private set; }
        internal int StartRequests { get; private set; }
        internal Func<string, LobbyPreparation>? OnStart { get; set; }

        public LobbyPreparation? GetCurrentLobby(string sessionToken)
        {
            return OnReadMembership is { } read ? read() : CurrentRoom;
        }

        public MatchActionReceipt VoteToExpelMatchPlayer(MatchExpulsionVoteRequest request)
        {
            throw new NotSupportedException();
        }

        public bool LeaveMatch(MatchLeaveRequest request)
        {
            return OnLeaveMatch?.Invoke(request) ?? throw new NotSupportedException();
        }

        public MatchActionReceipt RecycleMatchModule(MatchRecycleRequest request)
        {
            return OnRecycle?.Invoke(request) ?? throw new NotSupportedException();
        }

        public MatchActionReceipt UseMatchInversion(MatchInversionRequest request)
        {
            return OnInversion?.Invoke(request) ?? throw new NotSupportedException();
        }

        public MatchActionReceipt UseMatchMasterPlan(MatchMasterPlanRequest request)
        {
            return OnUseMasterPlan?.Invoke(request) ?? throw new NotSupportedException();
        }

        public MatchActionReceipt DismantleMatchTower(MatchDismantleRequest request)
        {
            return OnDismantle?.Invoke(request) ?? throw new NotSupportedException();
        }

        public MatchActionReceipt PlaceMatchCard(MatchPlaceRequest request)
        {
            return OnPlaceMatchCard?.Invoke(request) ?? throw new NotSupportedException();
        }

        public MatchPrivateHand GetMatchPrivateHand(string lobbyCode, string sessionToken)
        {
            throw new NotSupportedException();
        }

        public MatchSyncUpdate GetMatchUpdate(MatchSyncRequest request)
        {
            return OnReadMatch?.Invoke(request) ?? throw new NotSupportedException();
        }

        public LobbyPreparation GetPreparation(string lobbyCode, string sessionToken)
        {
            return Preparation ?? new LobbyPreparation { LobbyCode = lobbyCode };
        }

        public LobbyPreparation SetReady(string lobbyCode, bool isReady, string sessionToken)
        {
            ReadyRequests++;
            return OnReady?.Invoke(lobbyCode, isReady) ?? GetPreparation(lobbyCode, sessionToken);
        }

        public LobbyPreparation StartMatch(string lobbyCode, string sessionToken)
        {
            StartRequests++;
            return OnStart?.Invoke(lobbyCode) ?? GetPreparation(lobbyCode, sessionToken);
        }

        public bool LeaveLobby(string lobbyCode, string sessionToken)
        {
            return OnLeave?.Invoke(lobbyCode) ?? true;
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

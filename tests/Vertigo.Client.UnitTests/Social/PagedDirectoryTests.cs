using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Social;

public sealed class PagedDirectoryTests
{
    [Fact]
    public async Task LoadMore_TransientFailure_MatchesItems()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        fixture.Read = _ => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.TechnicalFailure(
            FailureKind.Timeout);
        await pager.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(25, pager.Items.Count);
    }

    [Fact]
    public async Task LoadMore_TransientFailure_ConfirmsHasMore()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        fixture.Read = _ => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.TechnicalFailure(
            FailureKind.Timeout);
        await pager.LoadMoreCommand.ExecuteAsync(null);

        Assert.True(pager.HasMore);
    }

    [Fact]
    public async Task LoadMore_TransientFailure_ConfirmsCanExecute()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        fixture.Read = _ => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.TechnicalFailure(
            FailureKind.Timeout);
        await pager.LoadMoreCommand.ExecuteAsync(null);

        Assert.True(pager.LoadMoreCommand.CanExecute(null));
    }

    [Fact]
    public async Task LoadMore_TransientFailure_RetainsError()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        fixture.Read = _ => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.TechnicalFailure(
            FailureKind.Timeout);
        await pager.LoadMoreCommand.ExecuteAsync(null);
        _ = pager.LoadMoreCommand.CanExecute(null);

        Assert.NotEmpty(pager.Error);
    }

    [Fact]
    public async Task LoadMore_TransientFailure_MatchesPagerItems()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        fixture.Read = _ => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.TechnicalFailure(
            FailureKind.Timeout);
        await pager.LoadMoreCommand.ExecuteAsync(null);
        _ = pager.LoadMoreCommand.CanExecute(null);

        FriendEntry extra = CreateRow("lastfriend");
        fixture.Read = _ => Succeed([entries[^1], extra]);
        await pager.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(26, pager.Items.Count);
    }

    [Fact]
    public async Task LoadMore_TransientFailure_RejectsHasMore()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        fixture.Read = _ => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.TechnicalFailure(
            FailureKind.Timeout);
        await pager.LoadMoreCommand.ExecuteAsync(null);
        _ = pager.LoadMoreCommand.CanExecute(null);

        FriendEntry extra = CreateRow("lastfriend");
        fixture.Read = _ => Succeed([entries[^1], extra]);
        await pager.LoadMoreCommand.ExecuteAsync(null);

        Assert.False(pager.HasMore);
    }

    [Fact]
    public async Task LoadMore_TransientFailure_LeavesEmptyError()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        fixture.Read = _ => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.TechnicalFailure(
            FailureKind.Timeout);
        await pager.LoadMoreCommand.ExecuteAsync(null);
        _ = pager.LoadMoreCommand.CanExecute(null);

        FriendEntry extra = CreateRow("lastfriend");
        fixture.Read = _ => Succeed([entries[^1], extra]);
        await pager.LoadMoreCommand.ExecuteAsync(null);

        Assert.Empty(pager.Error);
    }

    [Fact]
    public async Task Refresh_TransientFailure_MatchesItems()
    {
        Fixture fixture = new();
        var pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);
        fixture.Read = _ => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.TechnicalFailure(
            FailureKind.DependencyUnavailable);

        await pager.RefreshAsync(fixture.Session);

        Assert.Equal(25, pager.Items.Count);
    }

    [Fact]
    public async Task Refresh_TransientFailure_MatchesCanExecute()
    {
        Fixture fixture = new();
        var pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);
        fixture.Read = _ => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.TechnicalFailure(
            FailureKind.DependencyUnavailable);

        await pager.RefreshAsync(fixture.Session);

        Assert.True(pager.LoadMoreCommand.CanExecute(null));
    }

    [Fact]
    public async Task Refresh_TransientFailure_MatchesIsConfirmedEmpty()
    {
        Fixture fixture = new();
        var pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);
        fixture.Read = _ => ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.TechnicalFailure(
            FailureKind.DependencyUnavailable);

        await pager.RefreshAsync(fixture.Session);
        _ = pager.LoadMoreCommand.CanExecute(null);

        Assert.False(pager.IsConfirmedEmpty);
    }

    [Fact]
    public async Task LoadMore_InvalidPage_MatchesItems()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        FriendEntry valid = CreateRow("validplayer");
        fixture.Read = _ => Succeed([valid, new FriendEntry { Username = "missing-id" }]);
        await pager.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(entries, pager.Items);
    }

    [Fact]
    public async Task LoadMore_InvalidPage_FillsError()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        FriendEntry valid = CreateRow("validplayer");
        fixture.Read = _ => Succeed([valid, new FriendEntry { Username = "missing-id" }]);
        await pager.LoadMoreCommand.ExecuteAsync(null);

        Assert.NotEmpty(pager.Error);
    }

    [Fact]
    public async Task LoadMore_InvalidPage_RejectsCanExecute()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        FriendEntry valid = CreateRow("validplayer");
        fixture.Read = _ => Succeed([valid, new FriendEntry { Username = "missing-id" }]);
        await pager.LoadMoreCommand.ExecuteAsync(null);

        Assert.False(pager.LoadMoreCommand.CanExecute(null));
    }

    [Fact]
    public async Task Refresh_ScreenOrSessionChanges_ReusesSingle()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        FriendEntry previous = CreateRow("previous");
        FriendEntry current = CreateRow("current");
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        fixture.Read = scope =>
        {
            Interlocked.Increment(ref calls);
            if (scope == "first")
            {
                started.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
            }

            return Succeed(scope == "first" ? [previous] : [current]);
        };

        Task pending = pager.RefreshAsync(fixture.Session, "first");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        pager.Reset();
        fixture.ReplaceSession();
        await pager.RefreshAsync(fixture.Session, "second");
        await pager.RefreshAsync(fixture.Session, "second");
        release.Set();
        await pending;

        Assert.Same(current, pager.Items.First());
    }

    [Fact]
    public async Task Refresh_ScreenOrSessionChanges_HasOneItems()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        FriendEntry previous = CreateRow("previous");
        FriendEntry current = CreateRow("current");
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        fixture.Read = scope =>
        {
            Interlocked.Increment(ref calls);
            if (scope == "first")
            {
                started.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
            }

            return Succeed(scope == "first" ? [previous] : [current]);
        };

        Task pending = pager.RefreshAsync(fixture.Session, "first");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        pager.Reset();
        fixture.ReplaceSession();
        await pager.RefreshAsync(fixture.Session, "second");
        await pager.RefreshAsync(fixture.Session, "second");
        release.Set();
        await pending;

        Assert.Single(pager.Items);
    }

    [Fact]
    public async Task Refresh_ScreenOrSessionChanges_MatchesCalls()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        FriendEntry previous = CreateRow("previous");
        FriendEntry current = CreateRow("current");
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        int calls = 0;
        fixture.Read = scope =>
        {
            Interlocked.Increment(ref calls);
            if (scope == "first")
            {
                started.SetResult();
                if (!release.Wait(TimeSpan.FromSeconds(5)))
                {
                    throw new TimeoutException("The test did not reach its synchronization point.");
                }
            }

            return Succeed(scope == "first" ? [previous] : [current]);
        };

        Task pending = pager.RefreshAsync(fixture.Session, "first");
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        pager.Reset();
        fixture.ReplaceSession();
        await pager.RefreshAsync(fixture.Session, "second");
        await pager.RefreshAsync(fixture.Session, "second");
        release.Set();
        await pending;

        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Refresh_InvalidationDuringLoadMore_ReusesSingle()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        FriendEntry current = CreateRow("current");
        FriendEntry stale = CreateRow("stale");
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        fixture.Read = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            return Succeed([stale]);
        };
        Task pending = pager.LoadMoreCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        fixture.Read = _ => Succeed([current]);
        await pager.RefreshAsync(fixture.Session);
        release.Set();
        await pending;

        Assert.Same(current, pager.Items.First());
    }

    [Fact]
    public async Task Refresh_InvalidationDuringLoadMore_HasOneItems()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        FriendEntry current = CreateRow("current");
        FriendEntry stale = CreateRow("stale");
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        fixture.Read = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            return Succeed([stale]);
        };
        Task pending = pager.LoadMoreCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        fixture.Read = _ => Succeed([current]);
        await pager.RefreshAsync(fixture.Session);
        release.Set();
        await pending;

        Assert.Single(pager.Items);
    }

    [Fact]
    public async Task Refresh_InvalidationDuringLoadMore_RejectsHasMore()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        FriendEntry current = CreateRow("current");
        FriendEntry stale = CreateRow("stale");
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);

        fixture.Read = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            return Succeed([stale]);
        };
        Task pending = pager.LoadMoreCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        fixture.Read = _ => Succeed([current]);
        await pager.RefreshAsync(fixture.Session);
        release.Set();
        await pending;

        Assert.False(pager.HasMore);
    }

    [Fact]
    public async Task LoadMore_ProfileChanges_MatchesItems()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Read = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            return Succeed([CreateRow("continued")]);
        };
        Task pending = pager.LoadMoreCommand.ExecuteAsync(null);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        fixture.UpdateProfile();
        release.Set();
        await pending;

        Assert.Equal(26, pager.Items.Count);
    }

    [Fact]
    public async Task LoadMore_ProfileChanges_MatchesUsername()
    {
        Fixture fixture = new();
        PagedDirectory<FriendEntry, PlayerDirectoryCursor> pager = fixture.CreatePager();
        List<FriendEntry> entries = CreateRows();
        fixture.Read = _ => Succeed(entries, entries[^1]);
        await pager.RefreshAsync(fixture.Session);
        using ManualResetEventSlim release = new(false);
        TaskCompletionSource started = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Read = _ =>
        {
            started.SetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            return Succeed([CreateRow("continued")]);
        };
        Task pending = pager.LoadMoreCommand.ExecuteAsync(null);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        fixture.UpdateProfile();
        release.Set();
        await pending;

        Assert.Equal("continued", pager.Items[^1].Username);
    }

    private static List<FriendEntry> CreateRows()
    {
        return Enumerable.Range(0, 25).Select(index => CreateRow($"friend{index:D2}")).ToList();
    }

    private static FriendEntry CreateRow(string username)
    {
        return new FriendEntry { PlayerId = Guid.NewGuid(), Username = username };
    }

    private static ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>> Succeed(
        List<FriendEntry> rows, FriendEntry? next = null)
    {
        PlayerDirectoryCursor? cursor = next is null ? null : new PlayerDirectoryCursor
        {
            Kind = PlayerDirectoryKind.Friends, Username = next.Username, PlayerId = next.PlayerId
        };
        return ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>.Success(
            new DirectoryPage<FriendEntry, PlayerDirectoryCursor> { Items = rows, NextCursor = cursor });
    }

    private sealed class Fixture
    {
        private readonly PlayerSession _state = new(TimeProvider.System);

        internal Fixture()
        {
            ReplaceSession();
        }

        internal Func<string, ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>>> Read { get; set; }
            = _ => Succeed([]);

        internal long Session => _state.Generation ?? throw new InvalidOperationException();

        internal void UpdateProfile()
        {
            _state.UpdateProfile(Session, "updated", null);
        }

        internal void ReplaceSession()
        {
            _state.SetSession(new UserSession
            {
                Username = "fixture", Token = "test-token", IsGuest = false,
                PlayerId = Guid.NewGuid(), ExpiresAt = DateTime.UtcNow.AddMinutes(5)
            });
        }

        internal PagedDirectory<FriendEntry, PlayerDirectoryCursor> CreatePager()
        {
            SocialOperation operation = new(_state, new Guard(_state), new ClientErrorText(new TextLocalizer()));
            return new PagedDirectory<FriendEntry, PlayerDirectoryCursor>(new(
                input => Read(input.Scope),
                entry => entry.PlayerId == Guid.Empty ? null : entry.PlayerId,
                (cursor, entry, _) => cursor.PlayerId == entry.PlayerId), operation, "Social.FriendsFailed");
        }
    }

    private sealed class Guard(PlayerSession state) : ISessionGuard
    {
        public bool HasActiveSession()
        {
            return state.IsAuthenticated;
        }

        public bool IsCurrent(long session)
        {
            return state.IsCurrent(session);
        }

        public void Invalidate(long? session = null, string? messageKey = null)
        {
            if (session is not null)
            {
                state.Clear(session.Value);
            }
        }

        public string? TakeInvalidationMessage()
        {
            return null;
        }
    }
}

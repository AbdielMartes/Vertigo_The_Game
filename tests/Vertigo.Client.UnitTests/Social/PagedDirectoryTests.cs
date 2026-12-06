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
    public async Task LoadMore_TransientFailure_PreservesPageAndAllowsRetry()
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
        Assert.True(pager.HasMore);
        Assert.True(pager.LoadMoreCommand.CanExecute(null));
        Assert.NotEmpty(pager.Error);

        FriendEntry extra = CreateRow("lastfriend");
        fixture.Read = _ => Succeed([entries[^1], extra]);
        await pager.LoadMoreCommand.ExecuteAsync(null);

        Assert.Equal(26, pager.Items.Count);
        Assert.False(pager.HasMore);
        Assert.Empty(pager.Error);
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
    public async Task Refresh_ScreenOrSessionChanges_DiscardsLatePageAndLoadsNewContextOnce()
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
                Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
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

        Assert.Same(current, Assert.Single(pager.Items));
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Refresh_InvalidationDuringLoadMore_ReplacesPreviousCursor()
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
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            return Succeed([stale]);
        };
        Task pending = pager.LoadMoreCommand.ExecuteAsync(null);
        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));

        fixture.Read = _ => Succeed([current]);
        await pager.RefreshAsync(fixture.Session);
        release.Set();
        await pending;

        Assert.Same(current, Assert.Single(pager.Items));
        Assert.False(pager.HasMore);
    }

    [Fact]
    public async Task LoadMore_ProfileChanges_PreservesPendingPage()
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
            Assert.True(release.Wait(TimeSpan.FromSeconds(5)));
            return Succeed([CreateRow("continued")]);
        };
        Task pending = pager.LoadMoreCommand.ExecuteAsync(null);

        await started.Task.WaitAsync(TimeSpan.FromSeconds(5));
        fixture.UpdateProfile();
        release.Set();
        await pending;

        Assert.Equal(26, pager.Items.Count);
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

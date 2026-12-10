using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Resources;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Lifecycle;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class RankingViewModel : ViewModelBase, INavigationAware
{
    private const int PodiumSize = 3;

    private readonly IStatisticsClient _statistics;
    private readonly PlayerSession _session;
    private readonly UiNavigationContext _ui;
    private readonly Dictionary<(long Session, RankingScope Scope), Task<ClientResult<List<RankingEntry>>>>
        _pendingReads = new();
    private int _generation;
    private bool _active;
    private int _scopeIndex;
    private RankingScope _displayedScope;
    private long? _displayedSession;
    private RankingRow? _selectedRow;
    private IReadOnlyList<RankingRow> _rows = Array.Empty<RankingRow>();
    private string _status = string.Empty;
    private bool _canRetry;

    public PagedDirectory<RankingEntry, FriendsRankingCursor> FriendsPage { get; }

    public IRelayCommand BackCommand { get; }
    public IAsyncRelayCommand RefreshCommand { get; }
    public IRelayCommand ViewProfileCommand { get; }
    public IRelayCommand<Guid?> OpenProfileCommand { get; }

    public string LoadMoreText => _ui.Services.Text.Get("Directory.LoadMore");
    public IEnumerable<RankingRow> PodiumRows => Rows.Take(PodiumSize);
    public IEnumerable<RankingRow> RemainingRows => Rows.Skip(PodiumSize);
    public bool HasPodium => Rows.Count > 0;
    public bool HasRemainingRows => Rows.Count > PodiumSize;
    public bool CanRetry
    {
        get
        {
            return _canRetry;
        }
        private set
        {
            SetProperty(ref _canRetry, value);
        }
    }
    public string ViewProfileText => _ui.Services.Text.Get("Profile.View");
    public string ScopeText => _ui.Services.Text.Get("Ranking.Scope");
    public bool HasScopes => _session.RegisteredGeneration is not null;
    public IReadOnlyList<string> ScopeLabels =>
        [_ui.Services.Text.Get("Ranking.Global"), _ui.Services.Text.Get("Ranking.Friends"),
            _ui.Services.Text.Get("Ranking.Country")];

    public int ScopeIndex
    {
        get
        {
            return _scopeIndex;
        }
        set
        {
            if (value is >= 0 and <= 2 && SetProperty(ref _scopeIndex, value) && _active)
            {
                _ = LoadAsync();
            }
        }
    }

    public RankingRow? SelectedRow
    {
        get
        {
            return _selectedRow;
        }
        set
        {
            if (SetProperty(ref _selectedRow, value))
            {
                OnPropertyChanged(nameof(CanViewProfile));
            }
        }
    }

    public bool CanViewProfile => (SelectedRow?.PlayerId ?? Guid.Empty) != Guid.Empty;

    public string Title => _ui.Services.Text.Get("Home.Ranking");
    public string BackText => _ui.Services.Text.Get("Navigation.Back");
    public string RefreshText => _ui.Services.Text.Get("Community.Retry");
    public string PlayerText => _ui.Services.Text.Get("Ranking.Player");
    public string WinsText => _ui.Services.Text.Get("Ranking.Wins");
    public string FloorsText => _ui.Services.Text.Get("Ranking.Floors");

    public IReadOnlyList<RankingRow> Rows
    {
        get
        {
            return _rows;
        }
        private set
        {
            if (SetProperty(ref _rows, value))
            {
                OnPropertyChanged(nameof(PodiumRows));
                OnPropertyChanged(nameof(RemainingRows));
                OnPropertyChanged(nameof(HasPodium));
                OnPropertyChanged(nameof(HasRemainingRows));
            }
        }
    }

    public string Status
    {
        get
        {
            return _status;
        }
        private set
        {
            SetProperty(ref _status, value);
        }
    }

    public RankingViewModel(IStatisticsClient statistics, PlayerSession session, UiNavigationContext ui)
    {
        _statistics = statistics;
        _session = session;
        _ui = ui;
        FriendsPage = new(new(
            page => statistics.GetFriendsRankingPage(DirectoryPageItems.Request(page.Cursor), page.Token),
            entry => entry.MatchesWon >= 0 && entry.FloorsBuilt >= 0
                ? DirectoryPageItems.Player(entry.Username, entry.PlayerId) : null,
            (cursor, entry, _) => cursor.PlayerId == entry.PlayerId && cursor.Username == entry.Username
                && cursor.FloorsBuilt == entry.FloorsBuilt && cursor.MatchesWon == entry.MatchesWon),
            new SocialOperation(session, ui.Services.SessionGuard, ui.Services.Errors), "Error.Unknown");
        FriendsPage.PageApplied += (_, _) => RenderFriends();
        FriendsPage.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(FriendsPage.Error) && !string.IsNullOrEmpty(FriendsPage.Error))
            {
                Status = FriendsPage.Error;
                CanRetry = true;
            }
        };
        BackCommand = new RelayCommand(() => ui.Navigation.NavigateTo(NavigationPage.Home));
        RefreshCommand = new AsyncRelayCommand(LoadAsync);
        ViewProfileCommand = new RelayCommand(() => ui.OpenProfile(SelectedRow?.PlayerId));
        OpenProfileCommand = new RelayCommand<Guid?>(ui.OpenProfile);
    }

    public void OnNavigatedTo()
    {
        OnPropertyChanged(nameof(Title));
        OnPropertyChanged(nameof(BackText));
        OnPropertyChanged(nameof(RefreshText));
        OnPropertyChanged(nameof(LoadMoreText));
        OnPropertyChanged(nameof(PlayerText));
        OnPropertyChanged(nameof(WinsText));
        OnPropertyChanged(nameof(FloorsText));
        OnPropertyChanged(nameof(ViewProfileText));
        OnPropertyChanged(nameof(ScopeText));
        OnPropertyChanged(nameof(ScopeLabels));
        OnPropertyChanged(nameof(HasScopes));
        _active = true;
        _ = LoadAsync();
    }

    public void OnNavigatedFrom()
    {
        _active = false;
        _generation++;
        FriendsPage.Reset();
        SelectedRow = null;
        Rows = Array.Empty<RankingRow>();
        Status = string.Empty;
        CanRetry = false;
    }

    private async Task LoadAsync()
    {
        if (_session.Generation is long session)
        {
            int generation = ++_generation;
            CanRetry = false;
            RankingScope scope = _session.IsGuest ? RankingScope.Global : (RankingScope)ScopeIndex;
            if (_displayedScope != scope || _displayedSession != session)
            {
                _displayedScope = scope;
                _displayedSession = session;
                Rows = Array.Empty<RankingRow>();
                SelectedRow = null;
            }

            if (scope == RankingScope.Friends)
            {
                Status = _ui.Services.Text.Get("Ranking.Loading");
                await FriendsPage.RefreshAsync(session);
                return;
            }

            FriendsPage.Reset();
            Status = _ui.Services.Text.Get("Ranking.Loading");
            ClientResult<List<RankingEntry>> result = await ReadRankingAsync((session, scope));
            if (generation == _generation && _ui.Services.SessionGuard.IsCurrent(session))
            {
                ApplyRankingResult(result, session);
            }
        }
    }

    private async Task<ClientResult<List<RankingEntry>>> ReadRankingAsync((long Session, RankingScope Scope) key)
    {
        Task<ClientResult<List<RankingEntry>>> work;
        lock (_pendingReads)
        {
            if (_pendingReads.TryGetValue(key, out var pending) && !pending.IsCompleted)
            {
                work = pending;
            }
            else
            {
                work = _session.RunAsync<List<RankingEntry>>(key.Session,
                    key.Scope == RankingScope.Country ? _statistics.GetCountryRanking : _statistics.GetRanking);
                _pendingReads[key] = work;
            }
        }

        try
        {
            return await work;
        }
        finally
        {
            lock (_pendingReads)
            {
                if (ReferenceEquals(_pendingReads.GetValueOrDefault(key), work))
                {
                    _pendingReads.Remove(key);
                }
            }
        }
    }

    private void ApplyRankingResult(ClientResult<List<RankingEntry>> result, long session)
    {
        if (_ui.Services.Errors.IsUnauthorized(result))
        {
            _ui.Services.SessionGuard.Invalidate(session);
        }
        else if (result.IsSuccess && result.Value is { } entries)
        {
            RenderRows(entries);
        }
        else
        {
            Status = _ui.Services.Errors.FromResult(result, "Ranking.RefreshFailed");
            CanRetry = true;
        }
    }

    private void RenderFriends()
    {
        RenderRows(FriendsPage.Items);
    }

    private void RenderRows(IEnumerable<RankingEntry> entries)
    {
        Guid? selectedId = SelectedRow?.PlayerId;
        List<RankingRow> rows = new();
        foreach (RankingEntry entry in entries)
        {
            rows.Add(new RankingRow
            {
                Position = rows.Count + 1,
                PlayerId = entry.PlayerId,
                Username = entry.Username,
                MatchesWon = entry.MatchesWon,
                FloorsBuilt = entry.FloorsBuilt,
                Avatar = AvatarCatalog.Resolve(entry.AvatarId)
            });
        }

        Rows = rows;
        SelectedRow = rows.FirstOrDefault(row => row.PlayerId == selectedId);
        CanRetry = false;
        Status = rows.Count == 0 ? EmptyText() : string.Empty;
    }

    private string EmptyText()
    {
        return _ui.Services.Text.Get(_displayedScope switch
        {
            RankingScope.Friends => "Ranking.EmptyFriends",
            RankingScope.Country => "Ranking.EmptyCountry",
            _ => "Ranking.Empty"
        });
    }

}

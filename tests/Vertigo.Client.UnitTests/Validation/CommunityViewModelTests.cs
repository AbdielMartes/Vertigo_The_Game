using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Services;
using Vertigo.Client.UI.Utilities.Sessions.Interfaces;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Validation;

public sealed partial class CommunityViewModelTests
{
    [Theory]
    [InlineData(NavigationPage.Social)]
    [InlineData(NavigationPage.Ranking)]
    public void OpenProfile_CommunityPage_RecordsPlayer(NavigationPage source)
    {
        Fixture fixture = new();
        fixture.Ui.Navigation.NavigateTo(source);
        Guid playerId = Guid.NewGuid();

        fixture.Ui.OpenProfile(playerId);

        Assert.Equal(playerId, fixture.Ui.TakeProfile()?.PlayerId);
    }

    [Theory]
    [InlineData(NavigationPage.Social)]
    [InlineData(NavigationPage.Ranking)]
    public void OpenProfile_CommunityPage_RecordsOrigin(NavigationPage source)
    {
        Fixture fixture = new();
        fixture.Ui.Navigation.NavigateTo(source);
        Guid playerId = Guid.NewGuid();

        fixture.Ui.OpenProfile(playerId);

        Assert.Equal(source, fixture.Ui.TakeProfile()?.Source);
    }

    [Fact]
    public void TakeProfile_ConsumedTarget_DoesNotReopenTheProfile()
    {
        Fixture fixture = new();
        fixture.Ui.Navigation.NavigateTo(NavigationPage.Social);
        fixture.Ui.OpenProfile(Guid.NewGuid());
        fixture.Ui.TakeProfile();

        var target = fixture.Ui.TakeProfile();

        Assert.Null(target);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public async Task Ranking_OrderedEntries_MatchesPodiumRows(int count)
    {
        Fixture fixture = new();
        fixture.Client.Rows = Enumerable.Range(1, count)
            .Select(index => new RankingEntry { PlayerId = Guid.NewGuid(), Username = $"Tower{index}" })
            .ToList();
        RankingViewModel model = new(fixture.Client, fixture.Session, fixture.Ui);

        await model.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(Enumerable.Range(1, Math.Min(count, 3)), model.PodiumRows.Select(row => row.Position));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(5)]
    public async Task Ranking_OrderedEntries_MatchesRemainingRows(int count)
    {
        Fixture fixture = new();
        fixture.Client.Rows = Enumerable.Range(1, count)
            .Select(index => new RankingEntry { PlayerId = Guid.NewGuid(), Username = $"Tower{index}" })
            .ToList();
        RankingViewModel model = new(fixture.Client, fixture.Session, fixture.Ui);

        await model.RefreshCommand.ExecuteAsync(null);

        _ = Enumerable.Range(1, Math.Min(count, 3));

        Assert.Equal(Enumerable.Range(4, Math.Max(0, count - 3)), model.RemainingRows.Select(row => row.Position));
    }

    [Theory]
    [InlineData(FailureKind.DependencyUnavailable)]
    [InlineData(FailureKind.ServerUnreachable)]
    public async Task Ranking_SameFilterRefreshFails_MatchesRows(FailureKind failure)
    {
        Fixture fixture = new();
        fixture.Client.Rows = [new RankingEntry { PlayerId = Guid.NewGuid(), Username = "Tower" }];
        RankingViewModel model = new(fixture.Client, fixture.Session, fixture.Ui);
        await model.RefreshCommand.ExecuteAsync(null);
        fixture.Client.RankingFailure = failure;

        await model.RefreshCommand.ExecuteAsync(null);

        Assert.Single(model.Rows);
    }

    [Theory]
    [InlineData(FailureKind.DependencyUnavailable)]
    [InlineData(FailureKind.ServerUnreachable)]
    public async Task Ranking_SameFilterRefreshFails_MatchesCanRetry(FailureKind failure)
    {
        Fixture fixture = new();
        fixture.Client.Rows = [new RankingEntry { PlayerId = Guid.NewGuid(), Username = "Tower" }];
        RankingViewModel model = new(fixture.Client, fixture.Session, fixture.Ui);
        await model.RefreshCommand.ExecuteAsync(null);
        fixture.Client.RankingFailure = failure;

        await model.RefreshCommand.ExecuteAsync(null);

        Assert.True(model.CanRetry);
    }

    [Theory]
    [InlineData(FailureKind.DependencyUnavailable)]
    [InlineData(FailureKind.ServerUnreachable)]
    public async Task Ranking_SameFilterRefreshFails_MatchesStatus(FailureKind failure)
    {
        Fixture fixture = new();
        fixture.Client.Rows = [new RankingEntry { PlayerId = Guid.NewGuid(), Username = "Tower" }];
        RankingViewModel model = new(fixture.Client, fixture.Session, fixture.Ui);
        await model.RefreshCommand.ExecuteAsync(null);
        fixture.Client.RankingFailure = failure;

        await model.RefreshCommand.ExecuteAsync(null);

        Assert.True(model.Status.Length > 0);
    }

    [Fact]
    public async Task Ranking_QuickReturnToSameFilter_SharesInFlightQuery()
    {
        Fixture fixture = new();
        using ManualResetEventSlim release = new();
        TaskCompletionSource entered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        TaskCompletionSource rendered = new(TaskCreationOptions.RunContinuationsAsynchronously);
        fixture.Client.Rows = [new RankingEntry { PlayerId = Guid.NewGuid(), Username = "Tower" }];
        fixture.Client.BeforeRanking = () =>
        {
            entered.TrySetResult();
            if (!release.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("Test synchronization timed out.");
            }
        };
        RankingViewModel model = new(fixture.Client, fixture.Session, fixture.Ui);
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(model.Rows) && model.Rows.Count > 0)
            {
                rendered.TrySetResult();
            }
        };
        model.OnNavigatedTo();
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));

            model.ScopeIndex = 2;
            model.ScopeIndex = 0;
        }
        finally
        {
            release.Set();
        }

        await rendered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, fixture.Client.RankingReads);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_HasOneCountryChoices()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = Assert.Single(model.CountryChoices, option => option.Code == "MX");
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_HasOneAvatarChoices()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = Assert.Single(model.AvatarChoices, option => option.Id == 3);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_ConfirmsIsConfirmingUsername()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);

        Assert.True(model.IsConfirmingUsername);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_LeavesUnsetSaved()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);

        Assert.Null(fixture.Client.Saved);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_ReturnsSaved()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        ProfileUpdate sent = Assert.IsType<ProfileUpdate>(fixture.Client.Saved);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_MatchesUsername()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        ProfileUpdate sent = ((ProfileUpdate)fixture.Client.Saved!);

        Assert.Equal("NewTower", sent.Username);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_MatchesCountryCode()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        ProfileUpdate sent = ((ProfileUpdate)fixture.Client.Saved!);

        Assert.Equal("JP", sent.CountryCode);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_MatchesAvatarId()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        ProfileUpdate sent = ((ProfileUpdate)fixture.Client.Saved!);

        Assert.Equal(2, sent.AvatarId);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_MatchesSessionUsername()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.Equal("NewTower", fixture.Session.Username);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_ConfirmsIsEditing()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.True(model.IsEditing);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_MatchesDraftCountry()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.Equal("MX", model.DraftCountry?.Code);
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_MatchesDraftAvatar()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "MX");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.Equal(3, model.DraftAvatar?.Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData("CurrentName")]
    [InlineData("AB")]
    [InlineData("Bad Name")]
    [InlineData("TwentyOneCharactersXX")]
    public async Task ReviewUsername_InvalidOrExactCurrentName_RejectsIsConfirmingUsername(string name)
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = name;

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.False(model.IsConfirmingUsername);
    }

    [Theory]
    [InlineData("")]
    [InlineData("CurrentName")]
    [InlineData("AB")]
    [InlineData("Bad Name")]
    [InlineData("TwentyOneCharactersXX")]
    public async Task ReviewUsername_InvalidOrExactCurrentName_RetainsRenameError(string name)
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = name;

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.NotEmpty(model.RenameError);
    }

    [Theory]
    [InlineData("")]
    [InlineData("CurrentName")]
    [InlineData("AB")]
    [InlineData("Bad Name")]
    [InlineData("TwentyOneCharactersXX")]
    public async Task ReviewUsername_InvalidOrExactCurrentName_LeavesUnsetSaved(string name)
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = name;

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.Null(fixture.Client.Saved);
    }

    [Fact]
    public async Task CancelRename_ValidCaseChange_ConfirmsIsConfirmingUsername()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "currentName";
        model.ReviewUsernameCommand.Execute(null);

        Assert.True(model.IsConfirmingUsername);
    }

    [Fact]
    public async Task CancelRename_ValidCaseChange_LeavesUnsetSaved()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "currentName";
        model.ReviewUsernameCommand.Execute(null);

        model.CancelRenameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.Null(fixture.Client.Saved);
    }

    [Fact]
    public async Task CancelRename_ValidCaseChange_MatchesUsername()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "currentName";
        model.ReviewUsernameCommand.Execute(null);

        model.CancelRenameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.Equal("CurrentName", fixture.Session.Username);
    }

    [Fact]
    public async Task SaveProfile_SelectedCountryAndAvatar_HasOneCountryChoices()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        fixture.Client.ServerUsername = "LatestName";
        model.DraftCountry = Assert.Single(model.CountryChoices, option => option.Code == "NL");
    }

    [Fact]
    public async Task SaveProfile_SelectedCountryAndAvatar_HasOneAvatarChoices()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        fixture.Client.ServerUsername = "LatestName";
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "NL");
        model.DraftAvatar = Assert.Single(model.AvatarChoices, option => option.Id == 4);
    }

    [Fact]
    public async Task SaveProfile_SelectedCountryAndAvatar_ReturnsSaved()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        fixture.Client.ServerUsername = "LatestName";
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "NL");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 4);

        await model.SaveProfileCommand.ExecuteAsync(null);

        ProfileUpdate sent = Assert.IsType<ProfileUpdate>(fixture.Client.Saved);
    }

    [Fact]
    public async Task SaveProfile_SelectedCountryAndAvatar_MatchesUsername()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        fixture.Client.ServerUsername = "LatestName";
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "NL");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 4);

        await model.SaveProfileCommand.ExecuteAsync(null);

        ProfileUpdate sent = ((ProfileUpdate)fixture.Client.Saved!);

        Assert.Equal("LatestName", sent.Username);
    }

    [Fact]
    public async Task SaveProfile_SelectedCountryAndAvatar_MatchesCountryCode()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        fixture.Client.ServerUsername = "LatestName";
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "NL");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 4);

        await model.SaveProfileCommand.ExecuteAsync(null);

        ProfileUpdate sent = ((ProfileUpdate)fixture.Client.Saved!);

        Assert.Equal("NL", sent.CountryCode);
    }

    [Fact]
    public async Task SaveProfile_SelectedCountryAndAvatar_MatchesAvatarId()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        fixture.Client.ServerUsername = "LatestName";
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "NL");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 4);

        await model.SaveProfileCommand.ExecuteAsync(null);

        ProfileUpdate sent = ((ProfileUpdate)fixture.Client.Saved!);

        Assert.Equal(4, sent.AvatarId);
    }

    [Fact]
    public async Task SaveProfile_SelectedCountryAndAvatar_RejectsIsEditing()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        fixture.Client.ServerUsername = "LatestName";
        model.DraftCountry = model.CountryChoices.First(option => option.Code == "NL");
        model.DraftAvatar = model.AvatarChoices.First(option => option.Id == 4);

        await model.SaveProfileCommand.ExecuteAsync(null);

        Assert.False(model.IsEditing);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveProfile_LostReply_MatchesIsEditing(bool committed)
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.Single(option => option.Code == "NL");
        model.DraftAvatar = model.AvatarChoices.Single(option => option.Id == 4);
        fixture.Client.HasLostReply = true;
        fixture.Client.HasCommitted = committed;

        await model.SaveProfileCommand.ExecuteAsync(null);

        Assert.Equal(!committed, model.IsEditing);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveProfile_LostReply_MatchesWrites(bool committed)
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.Single(option => option.Code == "NL");
        model.DraftAvatar = model.AvatarChoices.Single(option => option.Id == 4);
        fixture.Client.HasLostReply = true;
        fixture.Client.HasCommitted = committed;

        await model.SaveProfileCommand.ExecuteAsync(null);

        Assert.Equal(1, fixture.Client.Writes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveProfile_LostReply_MatchesProfileReads(bool committed)
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.Single(option => option.Code == "NL");
        model.DraftAvatar = model.AvatarChoices.Single(option => option.Id == 4);
        fixture.Client.HasLostReply = true;
        fixture.Client.HasCommitted = committed;

        await model.SaveProfileCommand.ExecuteAsync(null);

        Assert.Equal(2, fixture.Client.ProfileReads);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveProfile_LostReply_MatchesDraftCountry(bool committed)
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.Single(option => option.Code == "NL");
        model.DraftAvatar = model.AvatarChoices.Single(option => option.Id == 4);
        fixture.Client.HasLostReply = true;
        fixture.Client.HasCommitted = committed;

        await model.SaveProfileCommand.ExecuteAsync(null);

        Assert.Equal("NL", model.DraftCountry?.Code);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SaveProfile_LostReply_MatchesDraftAvatar(bool committed)
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = model.CountryChoices.Single(option => option.Code == "NL");
        model.DraftAvatar = model.AvatarChoices.Single(option => option.Id == 4);
        fixture.Client.HasLostReply = true;
        fixture.Client.HasCommitted = committed;

        await model.SaveProfileCommand.ExecuteAsync(null);

        Assert.Equal(4, model.DraftAvatar?.Id);
    }

    private static async Task OpenEditAsync(ProfileViewModel model)
    {
        TaskCompletionSource loaded = new(TaskCreationOptions.RunContinuationsAsynchronously);
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(model.IsRecordAvailable) && model.IsRecordAvailable)
            {
                loaded.TrySetResult();
            }
        };
        model.OnNavigatedTo();
        await loaded.Task.WaitAsync(TimeSpan.FromSeconds(5));
        model.EditCommand.Execute(null);
        if (!model.IsEditing)
        {
            throw new InvalidOperationException("The profile fixture did not enter edit mode.");
        }
    }

    private sealed class Fixture
    {
        public PlayerSession Session { get; } = new(TimeProvider.System);
        public UiNavigationContext Ui { get; }
        public ClientStub Client { get; } = new();

        internal Fixture()
        {
            Session.SetSession(new UserSession
            {
                PlayerId = Guid.NewGuid(), Username = "CurrentName", Token = Guid.NewGuid().ToString(),
                ExpiresAt = DateTime.UtcNow.AddMinutes(5)
            });
            Navigator navigation = new();
            TextLocalizer text = new();
            Ui = new(navigation, new UiServices(new ClientErrorText(text), text, new SessionGuard(Session)));
        }

        internal ProfileViewModel Profile()
        {
            return new(new ProfileSession(Session, Client, Client), Ui);
        }
    }

    private sealed class SessionGuard(PlayerSession session) : ISessionGuard
    {
        public bool HasActiveSession()
        {
            return session.IsAuthenticated;
        }
        public bool IsCurrent(long generation)
        {
            return session.IsCurrent(generation);
        }
        public string? TakeInvalidationMessage()
        {
            return null;
        }
        public void Invalidate(long? generation = null, string? messageKey = null)
        {
            throw new InvalidOperationException("Unexpected invalidation.");
        }
    }

    internal sealed class ClientStub : IStatisticsClient, IAccountClient
    {
        private readonly PlayerMatchRecord _record = new() { CountryCode = "JP", AvatarId = 2 };

        internal ProfileUpdate? Saved { get; private set; }
        internal bool HasLostReply { get; set; }
        internal bool HasCommitted { get; set; }
        internal int ProfileReads { get; private set; }
        internal Guid? MissingProfileId { get; set; }
        internal int Writes { get; private set; }
        internal string ServerUsername { get; set; } = "CurrentName";
        internal List<RankingEntry> Rows { get; set; } = [];
        internal FailureKind RankingFailure { get; set; }
        internal int RankingReads => _rankingReads;
        internal Action? BeforeRanking { get; set; }
        private int _rankingReads;

        public ClientResult<List<RankingEntry>> GetRanking(string sessionToken)
        {
            Interlocked.Increment(ref _rankingReads);
            BeforeRanking?.Invoke();
            return RankingFailure == FailureKind.None ? ClientResult<List<RankingEntry>>.Success(Rows)
                : ClientResult<List<RankingEntry>>.TechnicalFailure(RankingFailure);
        }
        public ClientResult<PlayerMatchRecord> GetMyRecord(string sessionToken)
        {
            return ClientResult<PlayerMatchRecord>.Success(_record);
        }
        public ClientResult<PublicPlayerProfile> GetPlayerProfile(Guid playerId, string sessionToken)
        {
            ProfileReads++;
            if (playerId == MissingProfileId)
            {
                return ClientResult<PublicPlayerProfile>.BusinessFailure(
                    Vertigo.Contracts.Faults.ServiceErrorCodes.UserNotFound,
                    Vertigo.Contracts.Faults.ServiceMessageKeys.UserNotFound);
            }

            return ClientResult<PublicPlayerProfile>.Success(new()
            {
                Username = ServerUsername,
                Record = new PlayerMatchRecord { CountryCode = _record.CountryCode, AvatarId = _record.AvatarId }
            });
        }

        public ClientResult<bool> UpdateProfile(ProfileUpdate profile, string sessionToken)
        {
            Saved = profile;
            Writes++;
            if (HasCommitted)
            {
                ServerUsername = profile.Username;
                _record.CountryCode = profile.CountryCode;
                _record.AvatarId = profile.AvatarId;
            }
            return HasLostReply ? ClientResult<bool>.TechnicalFailure(FailureKind.Timeout)
                : ClientResult<bool>.Success(true);
        }

        public ClientResult<List<RankingEntry>> GetFriendsRanking(string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<List<RankingEntry>> GetCountryRanking(string sessionToken)
        {
            return ClientResult<List<RankingEntry>>.Success([]);
        }
        public ClientResult<DirectoryPage<RankingEntry, FriendsRankingCursor>> GetFriendsRankingPage(
            DirectoryPageRequest<FriendsRankingCursor> request, string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<AccessChallenge> BeginRegistration(AccountRegistration registration)
        {
            throw new NotSupportedException();
        }

        public ClientResult<bool> ConfirmRegistration(AccessConfirmation confirmation)
        {
            throw new NotSupportedException();
        }

        public ClientResult<AccountSecurityStatus> GetAccountSecurity(string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<AccountSecurityStep> BeginPasswordChange(PasswordChange change, string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<AccountSecurityStep> BeginEmailChange(EmailChange change, string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<AccountSecurityStep> ConfirmSecurityChange(AccessConfirmation confirmation, string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<AccountSecurityStep> ResendSecurityChange(Guid operationId, string token)
        {
            throw new NotSupportedException();
        }

        public ClientResult<bool> CancelSecurityChange(Guid operationId, string token)
        {
            throw new NotSupportedException();
        }


        public ClientResult<bool> RegisterAccount(AccountRegistration registration)
        {
            throw new NotSupportedException();
        }
        public ClientResult<bool> ChangePassword(PasswordChange change, string sessionToken)
        {
            throw new NotSupportedException();
        }
    }
}

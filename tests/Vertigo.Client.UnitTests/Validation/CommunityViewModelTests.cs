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

public sealed class CommunityViewModelTests
{
    [Theory]
    [InlineData(NavigationPage.Social)]
    [InlineData(NavigationPage.Ranking)]
    public void OpenProfile_CommunityPage_RecordsPlayerAndOrigin(NavigationPage source)
    {
        Fixture fixture = new();
        fixture.Ui.Navigation.NavigateTo(source);
        Guid playerId = Guid.NewGuid();

        fixture.Ui.OpenProfile(playerId);

        Assert.Equal((playerId, source), fixture.Ui.TakeProfile());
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
    public async Task Ranking_OrderedEntries_SplitsPodiumAndListWithoutChangingPositions(int count)
    {
        Fixture fixture = new();
        fixture.Client.Rows = Enumerable.Range(1, count)
            .Select(index => new RankingEntry { PlayerId = Guid.NewGuid(), Username = $"Tower{index}" })
            .ToList();
        RankingViewModel model = new(fixture.Client, fixture.Session, fixture.Ui);

        await model.RefreshCommand.ExecuteAsync(null);

        Assert.Equal(Enumerable.Range(1, Math.Min(count, 3)), model.PodiumRows.Select(row => row.Position));
        Assert.Equal(Enumerable.Range(4, Math.Max(0, count - 3)), model.RemainingRows.Select(row => row.Position));
    }

    [Fact]
    public async Task ConfirmUsername_OtherFieldsHaveDrafts_UsesStoredCountryAndAvatar()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.DraftCountry = Assert.Single(model.CountryChoices, option => option.Code == "MX");
        model.DraftAvatar = Assert.Single(model.AvatarChoices, option => option.Id == 3);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "NewTower";

        model.ReviewUsernameCommand.Execute(null);
        Assert.True(model.IsConfirmingUsername);
        Assert.Null(fixture.Client.Saved);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        ProfileUpdate sent = Assert.IsType<ProfileUpdate>(fixture.Client.Saved);
        Assert.Equal(("NewTower", "JP", 2), (sent.Username, sent.CountryCode, sent.AvatarId));
        Assert.Equal("NewTower", fixture.Session.Username);
        Assert.True(model.IsEditing);
        Assert.Equal(("MX", 3), (model.DraftCountry?.Code, model.DraftAvatar?.Id));
    }

    [Theory]
    [InlineData("")]
    [InlineData("CurrentName")]
    [InlineData("AB")]
    [InlineData("Bad Name")]
    [InlineData("TwentyOneCharactersXX")]
    public async Task ReviewUsername_InvalidOrExactCurrentName_DoesNotConfirmOrWrite(string name)
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = name;

        model.ReviewUsernameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.False(model.IsConfirmingUsername);
        Assert.NotEmpty(model.RenameError);
        Assert.Null(fixture.Client.Saved);
    }

    [Fact]
    public async Task CancelRename_ValidCaseChange_DoesNotSendTheConfirmedDraft()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        model.BeginRenameCommand.Execute(null);
        model.DraftUsername = "currentName";
        model.ReviewUsernameCommand.Execute(null);
        Assert.True(model.IsConfirmingUsername);

        model.CancelRenameCommand.Execute(null);
        await model.ConfirmUsernameCommand.ExecuteAsync(null);

        Assert.Null(fixture.Client.Saved);
        Assert.Equal("CurrentName", fixture.Session.Username);
    }

    [Fact]
    public async Task SaveProfile_SelectedCountryAndAvatar_KeepsCurrentServerName()
    {
        Fixture fixture = new();
        ProfileViewModel model = fixture.Profile();
        await OpenEditAsync(model);
        fixture.Client.ServerUsername = "LatestName";
        model.DraftCountry = Assert.Single(model.CountryChoices, option => option.Code == "NL");
        model.DraftAvatar = Assert.Single(model.AvatarChoices, option => option.Id == 4);

        await model.SaveProfileCommand.ExecuteAsync(null);

        ProfileUpdate sent = Assert.IsType<ProfileUpdate>(fixture.Client.Saved);
        Assert.Equal(("LatestName", "NL", 4), (sent.Username, sent.CountryCode, sent.AvatarId));
        Assert.False(model.IsEditing);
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
        Assert.True(model.IsEditing);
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

    private sealed class ClientStub : IStatisticsClient, IAccountClient
    {
        private readonly PlayerMatchRecord _record = new() { CountryCode = "JP", AvatarId = 2 };

        internal ProfileUpdate? Saved { get; private set; }
        internal string ServerUsername { get; set; } = "CurrentName";
        internal List<RankingEntry> Rows { get; set; } = [];

        public ClientResult<List<RankingEntry>> GetRanking(string sessionToken)
        {
            return ClientResult<List<RankingEntry>>.Success(Rows);
        }
        public ClientResult<PlayerMatchRecord> GetMyRecord(string sessionToken)
        {
            return ClientResult<PlayerMatchRecord>.Success(_record);
        }
        public ClientResult<PublicPlayerProfile> GetPlayerProfile(Guid playerId, string sessionToken)
        {
            return ClientResult<PublicPlayerProfile>.Success(new() { Username = ServerUsername, Record = _record });
        }

        public ClientResult<bool> UpdateProfile(ProfileUpdate profile, string sessionToken)
        {
            Saved = profile;
            return ClientResult<bool>.Success(true);
        }

        public ClientResult<List<RankingEntry>> GetFriendsRanking(string sessionToken)
        {
            throw new NotSupportedException();
        }
        public ClientResult<List<RankingEntry>> GetCountryRanking(string sessionToken)
        {
            throw new NotSupportedException();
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

        public ClientResult<bool> RevokeDeviceTrust(string sessionToken)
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

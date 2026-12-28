using Vertigo.Client.Core.Navigation;
using Vertigo.Client.UI.ViewModels;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Validation;

public sealed partial class CommunityViewModelTests
{
    private static readonly string[] GlobalRankingUsernames = ["Tower"];
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Ranking_EmptyCountryFilter_ReplacesStaleRows(bool returnToGlobal)
    {
        Fixture fixture = new();
        fixture.Client.Rows = [new RankingEntry { PlayerId = Guid.NewGuid(), Username = "Tower" }];
        RankingViewModel model = new(fixture.Client, fixture.Session, fixture.Ui);
        await model.RefreshCommand.ExecuteAsync(null);

        model.ScopeIndex = 2;
        await model.RefreshCommand.ExecuteAsync(null);
        if (returnToGlobal)
        {
            model.ScopeIndex = 0;
            await model.RefreshCommand.ExecuteAsync(null);
        }

        Assert.Equal(returnToGlobal ? GlobalRankingUsernames : Array.Empty<string>(),
            model.Rows.Select(row => row.Username));
    }

    [Fact]
    public async Task OpenProfile_MissingAfterValidProfile_DoesNotDisplayPriorRecord()
    {
        Fixture fixture = new();
        Guid missing = Guid.NewGuid();
        fixture.Client.MissingProfileId = missing;
        ProfileViewModel model = fixture.Profile();
        TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(model.IsRecordAvailable) && model.IsRecordAvailable)
            {
                ready.TrySetResult();
            }
        };
        fixture.Ui.Navigation.NavigateTo(NavigationPage.Ranking);
        fixture.Ui.OpenProfile(Guid.NewGuid());
        model.OnNavigatedTo();
        await ready.Task.WaitAsync(TimeSpan.FromSeconds(5));
        string expected = fixture.Ui.Services.Text.Get(ServiceMessageKeys.UserNotFound);
        TaskCompletionSource rejected = new(TaskCreationOptions.RunContinuationsAsynchronously);
        model.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(model.RecordStatus) && model.RecordStatus == expected)
            {
                rejected.TrySetResult();
            }
        };

        model.OnNavigatedFrom();
        fixture.Ui.Navigation.NavigateTo(NavigationPage.Ranking);
        fixture.Ui.OpenProfile(missing);
        model.OnNavigatedTo();
        await rejected.Task.WaitAsync(TimeSpan.FromSeconds(5));

        Assert.False(model.IsRecordAvailable);
    }
}

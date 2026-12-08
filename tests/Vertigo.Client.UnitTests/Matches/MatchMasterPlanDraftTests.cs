using Vertigo.Client.UI.ViewModels.Presentation;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class MatchMasterPlanDraftTests
{
    [Fact]
    public void TryAppend_ValidModules_ConfirmsTryAppend()
    {
        MatchMasterPlanDraft draft = new();

        Assert.True(draft.TryAppend(12, 15));
    }

    [Fact]
    public void TryAppend_ValidModules_RejectsCanPlay()
    {
        MatchMasterPlanDraft draft = new();

        _ = draft.TryAppend(12, 15);

        Assert.False(draft.CanPlay);
    }

    [Fact]
    public void TryAppend_ValidModules_ConfirmsDraftTryAppend()
    {
        MatchMasterPlanDraft draft = new();

        _ = draft.TryAppend(12, 15);

        Assert.True(draft.TryAppend(12, 24));
    }

    [Fact]
    public void TryAppend_ValidModules_DraftConfirmsTryAppend()
    {
        MatchMasterPlanDraft draft = new();

        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 24);

        Assert.True(draft.TryAppend(12, 32));
    }

    [Fact]
    public void TryAppend_ValidModules_ConfirmsCanPlay()
    {
        MatchMasterPlanDraft draft = new();

        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 24);
        _ = draft.TryAppend(12, 32);

        Assert.True(draft.CanPlay);
    }

    [Fact]
    public void TryAppend_ValidModules_MatchesModules()
    {
        MatchMasterPlanDraft draft = new();

        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 24);
        _ = draft.TryAppend(12, 32);

        Assert.Equal(new[] { 15, 24, 32 }, draft.Modules);
    }

    [Fact]
    public void TryAppend_DuplicateOrInvalidRise_ConfirmsTryAppend()
    {
        MatchMasterPlanDraft draft = new();

        Assert.True(draft.TryAppend(12, 15));
    }

    [Fact]
    public void TryAppend_DuplicateOrInvalidRise_RejectsTryAppend()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);

        Assert.False(draft.TryAppend(12, 15));
    }

    [Fact]
    public void TryAppend_DuplicateOrInvalidRise_RejectsDraftTryAppend()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);

        _ = draft.TryAppend(12, 15);

        Assert.False(draft.TryAppend(12, 26));
    }

    [Fact]
    public void TryAppend_DuplicateOrInvalidRise_DraftRejectsTryAppend()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);

        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 26);

        Assert.False(draft.TryAppend(12, 14));
    }

    [Fact]
    public void TryAppend_DuplicateOrInvalidRise_DraftRejectsTryAppend5()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);

        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 26);
        _ = draft.TryAppend(12, 14);

        Assert.False(draft.TryAppend(null, 20));
    }

    [Fact]
    public void TryAppend_DuplicateOrInvalidRise_MatchesModules()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);

        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 26);
        _ = draft.TryAppend(12, 14);
        _ = draft.TryAppend(null, 20);

        Assert.Equal(new[] { 15 }, draft.Modules);
    }

    [Fact]
    public void TryAppend_DuplicateOrInvalidRise_RejectsCanPlay()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);

        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 26);
        _ = draft.TryAppend(12, 14);
        _ = draft.TryAppend(null, 20);

        Assert.False(draft.CanPlay);
    }

    [Fact]
    public void RemoveLast_QueuedModule_ConfirmsTryAppend()
    {
        MatchMasterPlanDraft draft = new();

        Assert.True(draft.TryAppend(12, 15));
    }

    [Fact]
    public void RemoveLast_QueuedModule_ConfirmsDraftTryAppend()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);

        Assert.True(draft.TryAppend(12, 24));
    }

    [Fact]
    public void RemoveLast_QueuedModule_ConfirmsRemoved()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 24);

        bool removed = draft.RemoveLast();

        Assert.True(removed);
    }

    [Fact]
    public void RemoveLast_QueuedModule_RejectsCanPlay()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 24);

        _ = draft.RemoveLast();

        Assert.False(draft.CanPlay);
    }

    [Fact]
    public void RemoveLast_QueuedModule_RemovedConfirmsTryAppend()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 24);

        _ = draft.RemoveLast();

        Assert.True(draft.TryAppend(12, 20));
    }

    [Fact]
    public void RemoveLast_QueuedModule_MatchesModules()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 24);

        _ = draft.RemoveLast();
        _ = draft.TryAppend(12, 20);

        Assert.Equal(new[] { 15, 20 }, draft.Modules);
    }

    [Fact]
    public void IsStillInHand_MissingModule_ConfirmsTryAppend()
    {
        MatchMasterPlanDraft draft = new();

        Assert.True(draft.TryAppend(12, 15));
    }

    [Fact]
    public void IsStillInHand_MissingModule_ConfirmsDraftTryAppend()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);

        Assert.True(draft.TryAppend(12, 20));
    }

    [Fact]
    public void IsStillInHand_MissingModule_RejectsIsStillInHand()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 20);

        Assert.False(draft.IsStillInHand(new[] { 15, 26 }));
    }

    [Fact]
    public void IsStillInHand_MissingModule_ConfirmsIsStillInHand()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 20);

        _ = draft.IsStillInHand(new[] { 15, 26 });

        Assert.True(draft.IsStillInHand(new[] { 20, 15 }));
    }

    [Fact]
    public void IsStillInHand_MissingModule_LeavesEmptyModules()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 20);

        _ = draft.IsStillInHand(new[] { 15, 26 });
        _ = draft.IsStillInHand(new[] { 20, 15 });

        draft.Clear();

        Assert.Empty(draft.Modules);
    }

    [Fact]
    public void IsStillInHand_MissingModule_RejectsCanPlay()
    {
        MatchMasterPlanDraft draft = new();
        _ = draft.TryAppend(12, 15);
        _ = draft.TryAppend(12, 20);

        _ = draft.IsStillInHand(new[] { 15, 26 });
        _ = draft.IsStillInHand(new[] { 20, 15 });

        draft.Clear();

        Assert.False(draft.CanPlay);
    }
}

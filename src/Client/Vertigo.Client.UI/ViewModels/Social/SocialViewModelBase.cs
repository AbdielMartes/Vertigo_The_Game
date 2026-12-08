using System;
using System.Threading.Tasks;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.ViewModels.Utilities;

namespace Vertigo.Client.UI.ViewModels.Social;

public abstract partial class SocialViewModelBase : ViewModelBase
{
    private string _errorMessage = string.Empty;
    private bool _isBusy;
    private long _mutationRevision;

    protected SocialOperation Operation { get; }
    protected ITextLocalizer Text { get; }

    public string ErrorMessage
    {
        get
        {
            return _errorMessage;
        }
        protected set
        {
            SetProperty(ref _errorMessage, value);
        }
    }

    public bool IsBusy
    {
        get
        {
            return _isBusy;
        }
        protected set
        {
            SetProperty(ref _isBusy, value);
        }
    }

    protected SocialViewModelBase(SocialOperation operation, ITextLocalizer text)
    {
        Operation = operation;
        Text = text;
    }

    public void ClearError()
    {
        ErrorMessage = string.Empty;
    }

    protected void CompleteOperation(long generation)
    {
        if (Operation.IsCurrent(generation))
        {
            IsBusy = false;
        }
    }

    protected void ResetMutation()
    {
        _mutationRevision++;
        IsBusy = false;
    }

    protected async Task RunMutationAndRefreshAsync(long generation, Func<string, ClientResult<bool>> mutation,
        (string ErrorKey, Func<Task> Refresh, Action<string>? Report) presentation)
    {
        Action<string> report = presentation.Report ?? (message => ErrorMessage = message);
        report(string.Empty);
        IsBusy = true;
        long revision = ++_mutationRevision;
        bool refresh;
        try
        {
            ClientResult<bool> result = await Operation.RunAsync(generation, mutation);
            refresh = ShouldRefresh(result, (generation, revision), (report, presentation.ErrorKey));
        }
        finally
        {
            if (revision == _mutationRevision)
            {
                CompleteOperation(generation);
            }
        }

        if (refresh && revision == _mutationRevision && Operation.IsCurrent(generation))
        {
            await presentation.Refresh();
        }
    }
    private bool ShouldRefresh(ClientResult<bool> result, (long Session, long Revision) request,
        (Action<string> Report, string ErrorKey) feedback)
    {
        if (request.Revision != _mutationRevision || !Operation.Check(result, request.Session))
        {
            return false;
        }

        bool isConfirmed = result.IsSuccess && result.Value;
        if (!isConfirmed)
        {
            feedback.Report(Operation.Error(result, feedback.ErrorKey));
        }

        return isConfirmed || result.HasUnconfirmedOutcome;
    }
}

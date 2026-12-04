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

    protected async Task RunMutationAndRefreshAsync(long generation, Func<string, ClientResult<bool>> mutation,
        (string ErrorKey, Func<Task> Refresh, Action<string>? Report) presentation)
    {
        Action<string> report = presentation.Report ?? (message => ErrorMessage = message);
        report(string.Empty);
        IsBusy = true;
        bool refresh;
        try
        {
            ClientResult<bool> result = await Operation.RunAsync(generation, mutation);
            bool isCurrent = Operation.Check(result, generation);
            refresh = isCurrent && result.IsSuccess && result.Value;
            if (isCurrent && !refresh)
            {
                report(Operation.Error(result, presentation.ErrorKey));
            }
        }
        catch (Exception ex)
        {
            SocialOperation.RecordUnexpected(ex, nameof(RunMutationAndRefreshAsync));
            refresh = Operation.IsCurrent(generation);
            if (refresh)
            {
                report(Text.Get(presentation.ErrorKey));
            }
        }
        finally
        {
            CompleteOperation(generation);
        }

        if (refresh && Operation.IsCurrent(generation))
        {
            await presentation.Refresh();
        }
    }
}

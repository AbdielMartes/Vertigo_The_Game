using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.ViewModels.Utilities;

namespace Vertigo.Client.UI.ViewModels.Social;

public abstract class SocialViewModelBase : ObservableObject
{
    protected readonly SocialOperation Operation;
    protected readonly ITextLocalizer Text;
    private string _errorMessage = string.Empty;
    private bool _isBusy;

    protected SocialViewModelBase(SocialOperation operation, ITextLocalizer text)
    {
        Operation = operation;
        Text = text;
    }

    public string ErrorMessage
    {
        get => _errorMessage;
        protected set => SetProperty(ref _errorMessage, value);
    }

    public bool IsBusy
    {
        get => _isBusy;
        protected set => SetProperty(ref _isBusy, value);
    }

    protected void CompleteOperation(long generation)
    {
        if (Operation.IsCurrent(generation))
        {
            IsBusy = false;
        }
    }

    protected async Task RunMutationAndRefreshAsync(long generation, Func<string, ClientResult<bool>> mutation,
        (string ErrorKey, Func<Task> Refresh) presentation, Action<string>? report = null)
    {
        report ??= message => ErrorMessage = message;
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
        catch (Exception)
        {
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

    public void ClearError() => ErrorMessage = string.Empty;
}

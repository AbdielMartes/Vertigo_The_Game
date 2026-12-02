using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.UI.ViewModels;

namespace Vertigo.Client.UI.Views;

public partial class MainWindow : Window
{
    private Task? _accessCloseTask;

    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (!e.Cancel && _accessCloseTask is null
            && DataContext is MainViewModel { AccessContent: { IsClosing: false } access })
        {
            _accessCloseTask = access.PrepareToCloseAsync();
            if (!_accessCloseTask.IsCompletedSuccessfully)
            {
                e.Cancel = true;
                _ = FinishAccessCloseAsync(_accessCloseTask);
            }
        }
        else if (_accessCloseTask is not null)
        {
            e.Cancel = true;
        }
    }

    private async Task FinishAccessCloseAsync(Task pending)
    {
        await Task.Yield();
        try
        {
            await pending;
        }
        catch (Exception ex)
        {
            ClientDiagnostics.Log.CleanupFailed(nameof(FinishAccessCloseAsync), ex.GetBaseException().GetType().Name);
        }

        _accessCloseTask = null;
        Close();
    }
}

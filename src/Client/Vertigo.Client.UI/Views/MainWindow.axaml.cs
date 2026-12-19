using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.UI.ViewModels;

namespace Vertigo.Client.UI.Views;

public partial class MainWindow : Window
{
    private Task? _closeTask;
    private bool _isCloseReady;

    internal Func<Task>? StopAudio { get; init; }

    public MainWindow()
    {
        InitializeComponent();
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        base.OnClosing(e);
        if (_closeTask is not null)
        {
            e.Cancel = true;
        }
        else if (!e.Cancel && !_isCloseReady)
        {
            Task access = DataContext is MainViewModel { AccessContent: { IsClosing: false } model }
                ? model.PrepareToCloseAsync() : Task.CompletedTask;
            Task pending = Task.WhenAll(access, StopAudio?.Invoke() ?? Task.CompletedTask);
            if (!pending.IsCompletedSuccessfully)
            {
                e.Cancel = true;
                _closeTask = pending;
                _ = FinishCloseAsync(pending);
            }
        }
    }

    private async Task FinishCloseAsync(Task pending)
    {
        await Task.Yield();
        try
        {
            await pending;
        }
        catch (Exception ex)
        {
            ClientDiagnostics.Log.CleanupFailed(nameof(FinishCloseAsync), ex.GetBaseException().GetType().Name);
        }

        _closeTask = null;
        _isCloseReady = true;
        Close();
    }
}

using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vertigo.Client.UI.ViewModels;

namespace Vertigo.Client.UI.Views;

public partial class AccessView : UserControl
{
    private const double IllustrationBreakpoint = 760;
    private AccessConnectionViewModel? _connection;
    private bool _isAttached;

    public AccessView()
    {
        InitializeComponent();
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_isAttached)
        {
            ObserveConnection((DataContext as AccessViewModel)?.Connection);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        ObserveConnection((DataContext as AccessViewModel)?.Connection);
        Dispatcher.UIThread.Post(() => ConnectionSettingsButton.Focus());
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        _connection?.DiscardEdits();
        ObserveConnection(null);
        ConnectionSettingsButton.Flyout?.Hide();
        base.OnDetachedFromVisualTree(e);
    }

    private void ObserveConnection(AccessConnectionViewModel? connection)
    {
        if (_connection is not null)
        {
            _connection.ConnectionSaved -= OnConnectionSaved;
        }

        _connection = connection;
        if (_connection is not null)
        {
            _connection.ConnectionSaved += OnConnectionSaved;
        }
    }

    private void OnConfigureConnection(object? sender, RoutedEventArgs args)
    {
        ConnectionSettingsButton.Flyout?.ShowAt(ConnectionSettingsButton);
    }

    private void OnSettingsOpened(object? sender, EventArgs args)
    {
        Control initial = _connection?.HostExternallyManaged == true ? SettingsLanguageButton : ConnectionHostInput;
        Dispatcher.UIThread.Post(() => initial.Focus());
    }

    private void OnSettingsClosed(object? sender, EventArgs args)
    {
        _connection?.DiscardEdits();
    }

    private void OnCancelSettings(object? sender, RoutedEventArgs args)
    {
        ConnectionSettingsButton.Flyout?.Hide();
    }

    private void OnConnectionSaved(object? sender, EventArgs args)
    {
        ConnectionSettingsButton.Flyout?.Hide();
        Dispatcher.UIThread.Post(() => AccessUsername.Focus());
    }

    private void OnAccessSizeChanged(object? sender, SizeChangedEventArgs args)
    {
        WelcomeIllustration.IsVisible = args.NewSize.Width >= IllustrationBreakpoint;
    }
}

using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vertigo.Client.UI.ViewModels;

namespace Vertigo.Client.UI.Views;

public partial class AccessView : UserControl
{
    private const double IllustrationBreakpoint = 800;
    private const double IllustrationColumnWeight = 1.15;
    private const double ContentColumnSpacing = 24;
    private const double SettingsChromeHeight = 155;
    private const double SettingsMinimumHeight = 128;
    private const double SettingsMaximumHeight = 432;
    private AccessViewModel? _access;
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
            ObserveAccess(DataContext as AccessViewModel);
        }
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _isAttached = true;
        ObserveAccess(DataContext as AccessViewModel);
        Dispatcher.UIThread.Post(() => btnConnectionSettings.Focus());
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _isAttached = false;
        _access?.Connection.DiscardEdits();
        ObserveAccess(null);
        btnConnectionSettings.Flyout?.Hide();
        ResetPasswordVisibility();
        base.OnDetachedFromVisualTree(e);
    }

    private void ObserveAccess(AccessViewModel? access)
    {
        if (_access is not null)
        {
            _access.PropertyChanged -= OnAccessPropertyChanged;
            _access.Connection.ConnectionSaved -= OnConnectionSaved;
        }

        _access = access;
        if (_access is not null)
        {
            _access.PropertyChanged += OnAccessPropertyChanged;
            _access.Connection.ConnectionSaved += OnConnectionSaved;
        }
    }

    private void OnAccessPropertyChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(AccessViewModel.IsRegistering))
        {
            ResetPasswordVisibility();
            scrollAccessContent.Offset = default;
            Dispatcher.UIThread.Post(FocusUsername);
        }
        else if (args.PropertyName == nameof(AccessViewModel.IsVerificationOpen))
        {
            Dispatcher.UIThread.Post(FocusUsername);
        }
        else if (args.PropertyName == nameof(AccessViewModel.IsClosing) && _access?.IsClosing == true)
        {
            btnConnectionSettings.Flyout?.Hide();
        }
    }

    private void ResetPasswordVisibility()
    {
        txtAccessPassword.RevealPassword = false;
        txtRegisterPassword.RevealPassword = false;
        txtConfirmPassword.RevealPassword = false;
    }

    private void FocusUsername()
    {
        if (_access is { IsClosing: false } access)
        {
            if (access.IsVerificationOpen)
            {
                verificationForm.FocusCode();
            }
            else
            {
                TextBox username = access.IsRegistering ? txtRegisterUsername : txtAccessUsername;
                username.Focus();
            }
        }
    }

    private void OnConfigureConnection(object? sender, RoutedEventArgs args)
    {
        btnConnectionSettings.Flyout?.ShowAt(btnConnectionSettings);
    }

    private void OnSettingsOpened(object? sender, EventArgs args)
    {
        Control initial = _access?.Connection.HostExternallyManaged == true ? rdoSettingsLanguage : txtConnectionHost;
        Dispatcher.UIThread.Post(() => initial.Focus());
    }

    private void OnSettingsClosed(object? sender, EventArgs args)
    {
        _access?.Connection.DiscardEdits();
    }

    private void OnCancelSettings(object? sender, RoutedEventArgs args)
    {
        btnConnectionSettings.Flyout?.Hide();
    }

    private void OnConnectionSaved(object? sender, EventArgs args)
    {
        btnConnectionSettings.Flyout?.Hide();
        Dispatcher.UIThread.Post(FocusUsername);
    }

    private void OnExit(object? sender, RoutedEventArgs args)
    {
        if (TopLevel.GetTopLevel(this) is Window window)
        {
            window.Close();
        }
    }

    private void OnAccessSizeChanged(object? sender, SizeChangedEventArgs args)
    {
        bool showIllustration = args.NewSize.Width >= IllustrationBreakpoint;
        brdAccessHero.IsVisible = showIllustration;
        gridAccessContent.ColumnDefinitions[0].Width = showIllustration
            ? new GridLength(IllustrationColumnWeight, GridUnitType.Star)
            : new GridLength(0);
        gridAccessContent.ColumnSpacing = showIllustration ? ContentColumnSpacing : 0;
        scrollConnectionSettings.MaxHeight = Math.Clamp(args.NewSize.Height - SettingsChromeHeight,
            SettingsMinimumHeight, SettingsMaximumHeight);
    }
}

using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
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
            _access.PropertyChanged -= HandleAccessPropertyChanged;
            _access.Connection.ConnectionSaved -= HandleConnectionConnectionSaved;
        }

        _access = access;
        if (_access is not null)
        {
            _access.PropertyChanged += HandleAccessPropertyChanged;
            _access.Connection.ConnectionSaved += HandleConnectionConnectionSaved;
        }
    }

    private void HandleAccessPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(AccessViewModel.IsRegistering))
        {
            ResetPasswordVisibility();
            scrollAccessContent.Offset = default;
            Dispatcher.UIThread.Post(FocusUsername);
        }
        else if (eventArgs.PropertyName == nameof(AccessViewModel.IsVerificationOpen))
        {
            Dispatcher.UIThread.Post(FocusUsername);
        }
        else if (eventArgs.PropertyName == nameof(AccessViewModel.IsClosing) && _access?.IsClosing == true)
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

    private void HandleConfigureConnectionClick(object? sender, RoutedEventArgs eventArgs)
    {
        btnConnectionSettings.Flyout?.ShowAt(btnConnectionSettings);
    }

    private void HandleSettingsOpened(object? sender, EventArgs eventArgs)
    {
        Control initial = _access?.Connection.HostExternallyManaged == true ? rdoSettingsLanguage : txtConnectionHost;
        Dispatcher.UIThread.Post(() => initial.Focus());
    }

    private void HandleSettingsClosed(object? sender, EventArgs eventArgs)
    {
        _access?.Connection.DiscardEdits();
    }

    private void HandleCancelSettingsClick(object? sender, RoutedEventArgs eventArgs)
    {
        btnConnectionSettings.Flyout?.Hide();
    }

    private void HandleConnectionConnectionSaved(object? sender, EventArgs eventArgs)
    {
        btnConnectionSettings.Flyout?.Hide();
        Dispatcher.UIThread.Post(FocusUsername);
    }

    private void HandleExitClick(object? sender, RoutedEventArgs eventArgs)
    {
        if (TopLevel.GetTopLevel(this) is Window window)
        {
            window.Close();
        }
    }

    private void HandleAccessSizeChanged(object? sender, SizeChangedEventArgs eventArgs)
    {
        bool showIllustration = eventArgs.NewSize.Width >= IllustrationBreakpoint;
        brdAccessHero.IsVisible = showIllustration;
        gridAccessContent.ColumnDefinitions[0].Width = showIllustration
            ? new GridLength(IllustrationColumnWeight, GridUnitType.Star)
            : new GridLength(0);
        gridAccessContent.ColumnSpacing = showIllustration ? ContentColumnSpacing : 0;
        scrollConnectionSettings.MaxHeight = Math.Clamp(eventArgs.NewSize.Height - SettingsChromeHeight,
            SettingsMinimumHeight, SettingsMaximumHeight);
    }
}

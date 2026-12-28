using System;
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Vertigo.Client.UI.ViewModels.Security;

namespace Vertigo.Client.UI.Views;

public partial class AccountSecurityView : UserControl
{
    private AccountSecurityViewModel? _security;
    private bool _attached;

    public AccountSecurityView()
    {
        InitializeComponent();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        Observe(DataContext as AccountSecurityViewModel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        Observe(null);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        if (_attached)
        {
            Observe(DataContext as AccountSecurityViewModel);
        }
    }

    private void Observe(AccountSecurityViewModel? security)
    {
        if (_security is not null)
        {
            _security.PropertyChanged -= HandleSecurityPropertyChanged;
        }

        _security = security;
        if (_security is not null)
        {
            _security.PropertyChanged += HandleSecurityPropertyChanged;
        }
    }

    private void HandleSecurityPropertyChanged(object? sender, PropertyChangedEventArgs eventArgs)
    {
        if (eventArgs.PropertyName == nameof(AccountSecurityViewModel.IsCredentialChangeVisible))
        {
            txtSecurityCurrentPassword.RevealPassword = false;
            txtSecurityNewPassword.RevealPassword = false;
            txtSecurityPasswordConfirmation.RevealPassword = false;
            if (_security?.IsCredentialChangeVisible == true)
            {
                Dispatcher.UIThread.Post(() => txtSecurityCurrentPassword.Focus());
            }
        }
        else if (eventArgs.PropertyName == nameof(AccountSecurityViewModel.IsVerificationVisible)
            && _security?.IsVerificationVisible
            == true)
        {
            Dispatcher.UIThread.Post(securityVerification.FocusCode);
        }
    }
}

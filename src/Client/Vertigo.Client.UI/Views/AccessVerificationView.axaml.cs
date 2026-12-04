using Avalonia.Controls;

namespace Vertigo.Client.UI.Views;

public partial class AccessVerificationView : UserControl
{
    public AccessVerificationView()
    {
        InitializeComponent();
    }

    internal void FocusCode()
    {
        txtVerificationCode.Focus();
    }
}

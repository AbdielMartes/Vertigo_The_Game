using System;
using Avalonia;
using Avalonia.Controls;
using Vertigo.Client.UI.ViewModels;

namespace Vertigo.Client.UI.Views;

public partial class HomeView : UserControl
{
    private const double CompactContentWidth = 720;
    private const double CompactHeaderWidth = 620;
    private const double NotificationMenuChrome = 160;

    public HomeView()
    {
        InitializeComponent();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        btnNotifications.Flyout?.Hide();
        base.OnDetachedFromVisualTree(e);
    }

    private void HandleNotificationsOpened(object? sender, EventArgs eventArgs)
    {
        if (DataContext is HomeViewModel home)
        {
            home.Notifications.RefreshCommand.Execute(null);
        }
    }

    private void HandleHomeSizeChanged(object? sender, SizeChangedEventArgs eventArgs)
    {
        bool compactBody = eventArgs.NewSize.Width < CompactContentWidth;
        bool compactHeader = eventArgs.NewSize.Width < CompactHeaderWidth;
        txtLogout.IsVisible = !compactHeader;
        pathProfile.IsVisible = !compactHeader;
        gridHomeMenu.ColumnDefinitions[1].Width = new GridLength(compactBody ? 0 : 1.7, GridUnitType.Star);
        gridHomeMenu.Classes.Set("wide", !compactBody);
        gridHomeMenu.ColumnSpacing = compactBody ? 0 : 32;
        Grid.SetColumn(brdConstruction, compactBody ? 0 : 1);
        Grid.SetRow(brdConstruction, compactBody ? 1 : 0);
        gridHomeMenu.RowSpacing = compactBody ? 16 : 0;
        scrollNotifications.MaxHeight = Math.Clamp(eventArgs.NewSize.Height - NotificationMenuChrome, 84, 312);
    }
}

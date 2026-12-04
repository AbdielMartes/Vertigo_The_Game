using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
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

    private void OnNotificationsOpened(object? sender, EventArgs args)
    {
        if (DataContext is HomeViewModel home)
        {
            home.Notifications.RefreshCommand.Execute(null);
        }
    }

    private void OnHomeSizeChanged(object? sender, SizeChangedEventArgs args)
    {
        bool compactBody = args.NewSize.Width < CompactContentWidth;
        bool compactHeader = args.NewSize.Width < CompactHeaderWidth;
        txtLogout.IsVisible = !compactHeader;
        pathProfile.IsVisible = !compactHeader;
        gridHomeMenu.ColumnDefinitions[1].Width = new GridLength(compactBody ? 0 : 1.7, GridUnitType.Star);
        gridHomeMenu.Classes.Set("wide", !compactBody);
        gridHomeMenu.ColumnSpacing = compactBody ? 0 : 32;
        Grid.SetColumn(brdConstruction, compactBody ? 0 : 1);
        Grid.SetRow(brdConstruction, compactBody ? 1 : 0);
        gridHomeMenu.RowSpacing = compactBody ? 16 : 0;
        scrollNotifications.MaxHeight = Math.Clamp(args.NewSize.Height - NotificationMenuChrome, 84, 312);
    }
}

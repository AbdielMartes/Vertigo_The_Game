using System.Linq;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Vertigo.Client.UI.Controls;
using Vertigo.Client.UI.ViewModels;

namespace Vertigo.Client.UI.Views;

public partial class MatchView : UserControl
{
    private const int NarrowTowerColumns = 4;
    private const int WideTowerColumns = 8;
    private const double WideTowerThreshold = 560;

    public MatchView()
    {
        InitializeComponent();
        AddHandler(KeyDownEvent, ClearSelectionOnEscape, RoutingStrategies.Tunnel);
        lstMatchPiles.Loaded += (_, _) => UpdateTowerColumns();
        lstMatchPiles.SizeChanged += (_, _) => UpdateTowerColumns();
        FollowFeed(lstRecentMoves, scrRecentMoves);
        ChatScroll.FollowEnd(lstMatchChat, scrMatchChat);
    }

    private void ClearSelectionOnEscape(object? sender, KeyEventArgs args)
    {
        if (args.Key == Key.Escape && DataContext is MatchViewModel model
            && (model.IsExitConfirmationOpen || model.ClearModuleSelectionCommand.CanExecute(null)))
        {
            model.CancelMatchInteractionCommand.Execute(null);
            args.Handled = true;
        }
    }

    private void UpdateTowerColumns()
    {
        if (lstMatchPiles.GetVisualDescendants().OfType<UniformGrid>().FirstOrDefault() is { } towers)
        {
            int columns = lstMatchPiles.Bounds.Width >= WideTowerThreshold ? WideTowerColumns : NarrowTowerColumns;
            Classes.Set("compact-board", columns == NarrowTowerColumns);
            if (towers.Columns != columns)
            {
                towers.Columns = columns;
            }
        }
    }

    private static void FollowFeed(ItemsControl items, ScrollViewer viewport)
    {
        bool scrollQueued = false;
        items.Items.CollectionChanged += (_, _) => QueueScroll();
        viewport.SizeChanged += (_, _) => QueueScroll();

        void QueueScroll()
        {
            if (!scrollQueued)
            {
                scrollQueued = true;
                Dispatcher.UIThread.Post(() =>
                {
                    scrollQueued = false;
                    viewport.ScrollToEnd();
                }, DispatcherPriority.Loaded);
            }
        }
    }
}

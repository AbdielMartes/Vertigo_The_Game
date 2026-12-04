using System.Collections.Specialized;
using Avalonia.Controls;

namespace Vertigo.Client.UI.Controls;

internal static class ChatScroll
{
    private const double FollowTolerance = 24;

    internal static void FollowEnd(ItemsControl messages, ScrollViewer viewport)
    {
        bool following = true;
        messages.Items.CollectionChanged += (_, change) =>
        {
            if (change.Action == NotifyCollectionChangedAction.Reset)
            {
                following = true;
            }
        };
        viewport.ScrollChanged += (_, change) =>
        {
            bool layoutChanged = change.ExtentDelta.Y != 0 || change.ViewportDelta.Y != 0;
            if (layoutChanged && following)
            {
                viewport.ScrollToEnd();
            }
            else if (!layoutChanged && change.OffsetDelta.Y != 0)
            {
                following = viewport.Extent.Height - viewport.Viewport.Height - viewport.Offset.Y <= FollowTolerance;
            }
        };
    }
}

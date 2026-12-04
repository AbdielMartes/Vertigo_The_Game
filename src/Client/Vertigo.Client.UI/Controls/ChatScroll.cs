using System;
using System.Collections.Specialized;
using Avalonia.Controls;

namespace Vertigo.Client.UI.Controls;

internal static class ChatScroll
{
    private const double FollowTolerance = 24;

    internal static void FollowEnd(ItemsControl messages, ScrollViewer viewport)
    {
        bool scrollPending = false;
        messages.Items.CollectionChanged += (_, change) =>
        {
            bool added = change.Action == NotifyCollectionChangedAction.Add;
            bool atEnd = viewport.Offset.Y + viewport.Viewport.Height >= viewport.Extent.Height - FollowTolerance;
            if (!scrollPending && (change.Action == NotifyCollectionChangedAction.Reset || (added && atEnd)))
            {
                scrollPending = true;
                viewport.LayoutUpdated += ScrollAfterLayout;
            }
        };

        void ScrollAfterLayout(object? sender, EventArgs args)
        {
            viewport.LayoutUpdated -= ScrollAfterLayout;
            scrollPending = false;
            viewport.ScrollToEnd();
        }
    }
}

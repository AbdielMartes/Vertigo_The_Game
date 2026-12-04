using Avalonia;
using Avalonia.Controls;

namespace Vertigo.Client.UI.Views;

public partial class SocialView : UserControl
{
    private const double SingleColumnWidth = 760;

    public SocialView()
    {
        InitializeComponent();
    }

    private void OnSocialSizeChanged(object? sender, SizeChangedEventArgs args)
    {
        bool compact = args.NewSize.Width < SingleColumnWidth;
        gridFriends.ColumnDefinitions[1].Width = new GridLength(compact ? 0 : 1, GridUnitType.Star);
        Grid.SetColumn(brdSearch, compact ? 0 : 1);
        Grid.SetRow(brdSearch, compact ? 1 : 0);
        gridFriends.RowSpacing = compact ? 12 : 0;
        gridFriends.ColumnSpacing = compact ? 0 : 16;
    }
}

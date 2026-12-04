using Avalonia.Controls;
using Avalonia.Threading;

namespace Vertigo.Client.UI.Views;

public partial class PlayView : UserControl
{
    private const double WideActionsWidth = 760;

    public PlayView()
    {
        InitializeComponent();
        brdCreateLobby.PropertyChanged += (_, args) =>
        {
            if (args.Property == IsVisibleProperty)
            {
                // Wait until Avalonia finishes applying inherited bindings to the grid's children.
                Dispatcher.UIThread.Post(() => UpdateActionsLayout(Bounds.Width), DispatcherPriority.Loaded);
            }
        };
    }

    private void OnPlaySizeChanged(object? sender, SizeChangedEventArgs args) => UpdateActionsLayout(args.NewSize.Width);

    private void UpdateActionsLayout(double width)
    {
        bool showCreation = brdCreateLobby.IsVisible;
        bool wide = showCreation && width >= WideActionsWidth;
        int column = wide ? 1 : 0;
        int row = showCreation && !wide ? 1 : 0;
        if (Grid.GetColumn(brdCodeEntry) != column || Grid.GetRow(brdCodeEntry) != row)
        {
            gridPlayActions.ColumnDefinitions = new ColumnDefinitions(wide ? "*,*" : "*");
            gridPlayActions.RowDefinitions = new RowDefinitions(row == 0 ? "Auto" : "Auto,Auto");
            Grid.SetColumn(brdCodeEntry, column);
            Grid.SetRow(brdCodeEntry, row);
        }
    }
}

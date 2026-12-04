using System;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.UI.Controls;
using Vertigo.Client.UI.ViewModels;

namespace Vertigo.Client.UI.Views;

public partial class LobbyView : UserControl
{
    private const double WidePanelsWidth = 920;
    private const double CompactHeaderWidth = 620;
    private const double ChatViewportMinimumHeight = 300;
    private const double ChatViewportWideMaximumHeight = 760;
    private const double ChatViewportCompactMaximumHeight = 460;
    private const double ChatViewportVerticalMargins = 160;
    private static readonly TimeSpan ClipboardFeedbackDuration = TimeSpan.FromSeconds(3);

    private long _clipboardFeedbackVersion;

    public LobbyView()
    {
        InitializeComponent();
        ChatScroll.FollowEnd(lstLobbyChat, scrLobbyChat);
    }

    internal static async Task<bool> TryCopyAsync(string code, Func<string, Task>? writeText)
    {
        bool copied = false;
        try
        {
            if (writeText is not null)
            {
                await writeText(code);
                copied = true;
            }
        }
        catch (Exception ex)
        {
            ClientDiagnostics.Log.UnexpectedFailure(nameof(TryCopyAsync), ex.GetType().Name, ex.HResult);
        }

        return copied;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _clipboardFeedbackVersion++;
        btnCopyLobbyCode.IsEnabled = true;
        txtClipboardStatus.IsVisible = false;
        base.OnDetachedFromVisualTree(e);
    }

    private void HandleLobbySizeChanged(object? sender, SizeChangedEventArgs eventArgs)
    {
        bool wide = eventArgs.NewSize.Width >= WidePanelsWidth;
        bool compactHeader = eventArgs.NewSize.Width < CompactHeaderWidth;
        LayoutLobbyHeader(compactHeader);
        gridLobbyPanels.ColumnDefinitions = new ColumnDefinitions(wide ? "1.1*,*,1.4*" : "*");
        gridLobbyPanels.RowDefinitions = new RowDefinitions(wide ? "Auto" : "Auto,Auto,Auto");
        Grid.SetColumn(brdPreparation, wide ? 1 : 0);
        Grid.SetRow(brdPreparation, wide ? 0 : 1);
        Grid.SetColumn(brdLobbyChat, wide ? 2 : 0);
        Grid.SetRow(brdLobbyChat, wide ? 0 : 2);
        double chatMaximumHeight = wide ? ChatViewportWideMaximumHeight : ChatViewportCompactMaximumHeight;
        brdLobbyChat.Height = Math.Clamp(eventArgs.NewSize.Height - ChatViewportVerticalMargins,
            ChatViewportMinimumHeight, chatMaximumHeight);
    }

    private void LayoutLobbyHeader(bool compactHeader)
    {
        gridLobbyHeader.RowDefinitions = new RowDefinitions(compactHeader ? "Auto,Auto" : "Auto");
        Grid.SetRow(wrpLobbyTools, compactHeader ? 1 : 0);
        Grid.SetColumn(wrpLobbyTools, compactHeader ? 0 : 1);
        Grid.SetColumnSpan(wrpLobbyTools, compactHeader ? 2 : 1);
    }

    private async void HandleCopyCodeClick(object? sender, RoutedEventArgs eventArgs)
    {
        if (DataContext is LobbyViewModel room && room.LobbyCode.Length > 0 && btnCopyLobbyCode.IsEnabled)
        {
            string code = room.LobbyCode;
            btnCopyLobbyCode.IsEnabled = false;
            long version = ++_clipboardFeedbackVersion;
            IClipboard? clipboard = TopLevel.GetTopLevel(this)?.Clipboard;
            bool copied = await TryCopyAsync(code, clipboard is null ? null : clipboard.SetTextAsync);
            if (version == _clipboardFeedbackVersion)
            {
                btnCopyLobbyCode.IsEnabled = true;
                if (ReferenceEquals(DataContext, room) && room.LobbyCode == code)
                {
                    txtClipboardStatus.Text = copied ? room.CopiedText : room.CopyFailedText;
                    txtClipboardStatus.IsVisible = true;
                    await Task.Delay(ClipboardFeedbackDuration);
                    if (version == _clipboardFeedbackVersion)
                    {
                        txtClipboardStatus.IsVisible = false;
                    }
                }
            }
        }
    }
}

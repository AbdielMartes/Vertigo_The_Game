using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input.Platform;
using Avalonia.Input;
using Avalonia.Threading;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Interface;

public sealed partial class InterfaceJourneyTests
{
    private const string ConfirmedChatText = "Buena jugada";
    private static readonly string[] SingleConfirmedChatMessage = [ConfirmedChatText];

    [Theory]
    [InlineData("es", "No se pudo confirmar la entrega del mensaje. Se conservó el borrador.")]
    [InlineData("en", "Message delivery could not be confirmed. Your draft was kept.")]
    public async Task SendMatchChat_WithUnconfirmedReply_ShowsLocalizedOutcome(string language, string expected)
    {
        string message = await ReadAsync(async ui =>
        {
            _ = await OpenPlanBoardAsync(ui);
            ui.Match.DraftMessage = "Buena jugada";
            ui.Chat.OnSend = _ => ClientResult<bool>.TechnicalFailure(FailureKind.ChannelClosed);

            await ui.Match.SendChatCommand.ExecuteAsync(null);

            return ui.Match.ChatStatus;
        }, language);

        Assert.Equal(expected, message);
    }

    [Fact]
    public async Task SendMatchChat_WithUnconfirmedReplyAndCallback_DisplaysOneConfirmedMessage()
    {
        string[] timeline = await ReadAsync(async ui =>
        {
            MatchSyncUpdate full = await OpenPlanBoardAsync(ui);
            ui.Match.DraftMessage = ConfirmedChatText;
            ui.Chat.OnSend = _ => ClientResult<bool>.TechnicalFailure(FailureKind.ChannelClosed);

            await ui.Match.SendChatCommand.ExecuteAsync(null);
            LobbyChatMessage observed = new()
            {
                LobbyCode = RoomCode, MatchId = full.MatchId, SenderId = full.PlayerId,
                SenderUsername = "Builder", Text = ConfirmedChatText, Sequence = 1
            };
            ui.Match.ApplyChatNotification(ui.SessionGeneration, observed);
            ui.Match.ApplyChatNotification(ui.SessionGeneration, observed);

            return ui.Match.ChatMessages.Select(row => row.Text).ToArray();
        });

        Assert.Equal(SingleConfirmedChatMessage, timeline);
    }

    [Theory]
    [InlineData(false, "")]
    [InlineData(false, "   ")]
    [InlineData(false, "Hola 😀")]
    [InlineData(false, "Hola <")]
    [InlineData(false, "Hola\nmundo")]
    [InlineData(true, "")]
    [InlineData(true, "   ")]
    [InlineData(true, "Hola 😀")]
    [InlineData(true, "Hola <")]
    [InlineData(true, "Hola\nmundo")]
    public async Task SendChat_EmptyOrInvalidPaste_DoesNotSendOrShowMessage(bool inMatch, string draft)
    {
        var state = await ReadAsync(async ui =>
        {
            if (inMatch)
            {
                await OpenPlanBoardAsync(ui);
            }
            else
            {
                OpenPlay(ui);
                await ui.ClickAsync(ui.Play.CreateCommand);
            }

            TextBox editor = ui.Control<TextBox>(inMatch ? "txtMatchMessage" : "txtLobbyMessage");
            editor.Focus();
            await ui.Window.Clipboard!.SetTextAsync(draft);

            editor.Paste();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);
            ui.Window.KeyPress(Key.Enter, RawInputModifiers.None, PhysicalKey.Enter, "\r");
            var send = inMatch ? ui.Match.SendChatCommand : ui.Lobby.SendMessageCommand;
            await (send.ExecutionTask ?? Task.CompletedTask);

            return inMatch ? (ui.Chat.MatchSends, ui.Match.ChatMessages.Count)
                : (ui.Chat.Sends, ui.Lobby.Messages.Count);
        });

        Assert.Equal((0, 0), state);
    }
}

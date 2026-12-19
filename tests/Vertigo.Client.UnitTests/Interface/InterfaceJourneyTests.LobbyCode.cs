using System.Globalization;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Threading;

namespace Vertigo.Client.UnitTests.Interface;

public sealed partial class InterfaceJourneyTests
{
    [Theory]
    [InlineData("ABC234", "ABC234")]
    [InlineData("abcxyz", "ABCXYZ")]
    [InlineData("yz6789", "YZ6789")]
    [InlineData("!", "")]
    [InlineData(" ", "")]
    [InlineData("😀", "")]
    [InlineData("é", "")]
    [InlineData("ſ", "")]
    [InlineData("Ａ", "")]
    [InlineData("i", "")]
    [InlineData("O", "")]
    [InlineData("0", "")]
    [InlineData("1", "")]
    [InlineData("abcdefgh", "ABCDEF")]
    public async Task TypeLobbyCode_WithMixedInput_KeepsOnlyAcceptedText(string input, string expected)
    {
        string? text = await ReadAsync(ui =>
        {
            OpenPlay(ui);
            TextBox editor = CodeEditor(ui);

            ui.TypeText(editor, input);

            return Task.FromResult(editor.Text);
        });

        Assert.Equal(expected, text ?? string.Empty);
    }

    [Fact]
    public async Task TypeLobbyCode_WithTurkishCulture_RejectsDotlessI()
    {
        string? text = await ReadAsync(ui =>
        {
            OpenPlay(ui);
            TextBox editor = CodeEditor(ui);
            CultureInfo original = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("tr-TR");

                ui.TypeText(editor, "ı");

                return Task.FromResult(editor.Text);
            }
            finally
            {
                CultureInfo.CurrentCulture = original;
            }
        });

        Assert.Empty(text ?? string.Empty);
    }

    [Theory]
    [InlineData("def789", "DEF789")]
    [InlineData("DE 789", "ABC234")]
    [InlineData("DE-789", "ABC234")]
    [InlineData("DEé789", "ABC234")]
    [InlineData("DE😀89", "ABC234")]
    [InlineData("DEF789A", "ABC234")]
    public async Task PasteLobbyCode_OverSelectedCode_ReplacesOnlyWithValidText(string clipboard, string expected)
    {
        string? text = await ReadAsync(async ui =>
        {
            OpenPlay(ui);
            TextBox editor = CodeEditor(ui);
            ui.TypeText(editor, "ABC234");
            editor.SelectAll();
            await ui.Window.Clipboard!.SetTextAsync(clipboard);

            editor.Paste();
            await Dispatcher.UIThread.InvokeAsync(() => { }, DispatcherPriority.Background);

            return editor.Text;
        });

        Assert.Equal(expected, text);
    }

    [Fact]
    public async Task TypeLobbyCode_OverMiddleSelection_ReplacesOnlyTheSelection()
    {
        string? text = await ReadAsync(ui =>
        {
            OpenPlay(ui);
            TextBox editor = CodeEditor(ui);
            ui.TypeText(editor, "ABC234");
            editor.SelectionStart = 1;
            editor.SelectionEnd = 3;

            ui.TypeText(editor, "xy");

            return Task.FromResult(editor.Text);
        });

        Assert.Equal("AXY234", text);
    }

    [Fact]
    public async Task TypeLobbyCode_WhenFull_DoesNotAppendAnotherCharacter()
    {
        string? text = await ReadAsync(ui =>
        {
            OpenPlay(ui);
            TextBox editor = CodeEditor(ui);
            ui.TypeText(editor, "ABC234");

            ui.TypeText(editor, "5");

            return Task.FromResult(editor.Text);
        });

        Assert.Equal("ABC234", text);
    }

    [Fact]
    public async Task TypeLobbyCode_AfterBackspaceInTheMiddle_InsertsAtTheCaret()
    {
        string? text = await ReadAsync(ui =>
        {
            OpenPlay(ui);
            TextBox editor = CodeEditor(ui);
            ui.TypeText(editor, "ABC234");
            editor.CaretIndex = 3;

            ui.Window.KeyPress(Key.Back, RawInputModifiers.None, PhysicalKey.Backspace, null);
            ui.TypeText(editor, "x");

            return Task.FromResult(editor.Text);
        });

        Assert.Equal("ABX234", text);
    }
}

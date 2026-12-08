using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Vertigo.Client.UI.Controls;
using Vertigo.Contracts.Models;
using Vertigo.Registration;

namespace Vertigo.Client.UnitTests.Validation;

public sealed class LimitedTextBoxTests
{
    [Theory]
    [InlineData(RegistrationRules.UsernameMaximumLength, false)]
    [InlineData(RegistrationRules.EmailMaximumLength, false)]
    [InlineData(RegistrationRules.PasswordMaximumLength, true)]
    [InlineData(VerificationCodeRules.Length, true)]
    public async Task TypingAndPaste_SelectionNearLimit_MatchesText(int maximum, bool strict)
    {
        LimitedTextBox editor = new() { MaxLength = maximum, IsOversizedPasteRejected = strict };
        string initial = new('a', maximum - 1);
        Type(editor, initial);
        Type(editor, "b");
        Type(editor, "c");

        Assert.Equal(initial + "b", editor.Text);
    }

    [Theory]
    [InlineData(RegistrationRules.UsernameMaximumLength, false)]
    [InlineData(RegistrationRules.EmailMaximumLength, false)]
    [InlineData(RegistrationRules.PasswordMaximumLength, true)]
    [InlineData(VerificationCodeRules.Length, true)]
    public async Task TypingAndPaste_SelectionNearLimit_MatchesEditorText(int maximum, bool strict)
    {
        LimitedTextBox editor = new() { MaxLength = maximum, IsOversizedPasteRejected = strict };
        string initial = new('a', maximum - 1);
        Type(editor, initial);
        Type(editor, "b");
        Type(editor, "c");

        editor.SelectAll();
        string replacement = new('x', maximum);
        await PasteAsync(editor, replacement + "y");

        Assert.Equal(strict ? initial + "b" : replacement, editor.Text);
    }

    [Theory]
    [InlineData(RegistrationRules.UsernameMaximumLength, false)]
    [InlineData(RegistrationRules.EmailMaximumLength, false)]
    [InlineData(RegistrationRules.PasswordMaximumLength, true)]
    [InlineData(VerificationCodeRules.Length, true)]
    public async Task TypingAndPaste_SelectionNearLimit_MatchesTextReplacement(int maximum, bool strict)
    {
        LimitedTextBox editor = new() { MaxLength = maximum, IsOversizedPasteRejected = strict };
        string initial = new('a', maximum - 1);
        Type(editor, initial);
        Type(editor, "b");
        Type(editor, "c");

        editor.SelectAll();
        string replacement = new('x', maximum);
        await PasteAsync(editor, replacement + "y");

        editor.SelectAll();
        await PasteAsync(editor, replacement);

        Assert.Equal(replacement, editor.Text);
    }

    [Theory]
    [InlineData("áZ", "aáb")]
    [InlineData("a\u0301Z", "ab")]
    [InlineData("😀Z", "ab")]
    public async Task PasteInMiddle_MulticodePointText_KeepsSuffixAndWholeTextElements(
        string clipboard,
        string expected)
    {
        LimitedTextBox editor = new() { MaxLength = 3, Text = "ab", CaretIndex = 1 };

        await PasteAsync(editor, clipboard);

        Assert.Equal(expected, editor.Text);
    }

    [Fact]
    public async Task PasteInMiddle_Replacement_MatchesText()
    {
        LimitedTextBox editor = new() { MaxLength = 4, Text = "abcd", SelectionStart = 1, SelectionEnd = 3 };
        await PasteAsync(editor, "éX");

        Assert.Equal("aéXd", editor.Text);
    }

    [Fact]
    public async Task PasteInMiddle_Replacement_MatchesEditorText()
    {
        LimitedTextBox editor = new() { MaxLength = 4, Text = "abcd", SelectionStart = 1, SelectionEnd = 3 };
        await PasteAsync(editor, "éX");

        editor.Undo();

        Assert.Equal("abcd", editor.Text);
    }

    [Fact]
    public async Task PasteInMiddle_Replacement_EditorMatchesText()
    {
        LimitedTextBox editor = new() { MaxLength = 4, Text = "abcd", SelectionStart = 1, SelectionEnd = 3 };
        await PasteAsync(editor, "éX");

        editor.Undo();
        editor.Redo();

        Assert.Equal("aéXd", editor.Text);
    }

    [Fact]
    public async Task VerificationPaste_LeadingZeroesAndInvalidInputs_MatchesText()
    {
        LimitedTextBox editor = new() { MaxLength = VerificationCodeRules.Length, IsOversizedPasteRejected = true };
        await PasteAsync(editor, "00001");
        Type(editor, "2");

        Assert.Equal("000012", editor.Text);
    }

    [Fact]
    public async Task VerificationPaste_LeadingZeroesAndInvalidInputs_MatchesEditorText()
    {
        LimitedTextBox editor = new() { MaxLength = VerificationCodeRules.Length, IsOversizedPasteRejected = true };
        await PasteAsync(editor, "00001");
        Type(editor, "2");
        editor.SelectAll();
        await PasteAsync(editor, "0000123");
        await PasteAsync(editor, "12\n34");

        Assert.Equal("000012", editor.Text);
    }

    [Fact]
    public async Task ChatEditor_NormalizedInputAndOverflow_MatchesText()
    {
        ChatTextBox editor = new();
        string almostFull = new('a', MatchChatRules.MaximumLength - 1);
        Type(editor, almostFull);
        await PasteAsync(editor, "n\u0303X");
        Type(editor, "Y");

        Assert.Equal(almostFull + "n\u0303", editor.Text);
    }

    [Fact]
    public async Task ChatEditor_NormalizedInputAndOverflow_MatchesValidateMaximumLength()
    {
        ChatTextBox editor = new();
        string almostFull = new('a', MatchChatRules.MaximumLength - 1);
        Type(editor, almostFull);
        await PasteAsync(editor, "n\u0303X");
        Type(editor, "Y");

        Assert.Equal(MatchChatRules.MaximumLength, MatchChatRules.Validate(editor.Text).Length);
    }

    [Fact]
    public async Task ChatEditor_NormalizedInputAndOverflow_MatchesGetHorizontalScrollBarVisibilityHidden()
    {
        ChatTextBox editor = new();
        string almostFull = new('a', MatchChatRules.MaximumLength - 1);
        Type(editor, almostFull);
        await PasteAsync(editor, "n\u0303X");
        Type(editor, "Y");

        Assert.Equal(ScrollBarVisibility.Hidden, ScrollViewer.GetHorizontalScrollBarVisibility(editor));
    }

    private static void Type(TextBox editor, string text)
    {
        editor.RaiseEvent(new TextInputEventArgs { RoutedEvent = InputElement.TextInputEvent, Text = text });
    }

    private static Task PasteAsync(LimitedTextBox editor, string text)
    {
        return editor.PasteAsync(() => Task.FromResult<string?>(text));
    }
}

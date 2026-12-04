using System;
using System.Buffers;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Interactivity;
using Vertigo.Client.Networking.Diagnostics;

namespace Vertigo.Client.UI.Controls;

public class LimitedTextBox : TextBox
{
    private static readonly SearchValues<char> NonLiteralPasteCharacters =
        SearchValues.Create("\r\n\v\f\u0085\u2028\u2029\u007f");

    public LimitedTextBox() => PastingFromClipboard += OnPaste;

    protected override Type StyleKeyOverride => typeof(TextBox);

    public bool RejectOversizedPaste { get; set; }

    protected override void OnTextInput(TextInputEventArgs e)
    {
        if (!e.Handled && !IsReadOnly && e.Text is { Length: > 0 } input)
        {
            InsertInput(input[..GetAcceptedLength(input, false)]);
            e.Handled = true;
        }
        else
        {
            base.OnTextInput(e);
        }
    }

    protected virtual bool FitsInput(ReadOnlySpan<char> input, string text, (int Start, int End) selection)
    {
        return MaxLength <= 0 || input.Length <= MaxLength - (text.Length - (selection.End - selection.Start));
    }

    protected virtual void InsertInput(string input)
    {
        if (input.Length > 0)
        {
            SelectedText = input;
        }
    }

    private async void OnPaste(object? sender, RoutedEventArgs e)
    {
        if (!e.Handled && TopLevel.GetTopLevel(this)?.Clipboard is { } clipboard)
        {
            e.Handled = true;
            await PasteAsync(clipboard.TryGetTextAsync);
        }
    }

    internal async Task PasteAsync(Func<Task<string?>> readClipboard)
    {
        if (IsReadOnly || !IsEffectivelyEnabled)
        {
            return;
        }

        var original = (Text, SelectionStart, SelectionEnd, IsFocused);
        TopLevel? root = TopLevel.GetTopLevel(this);
        try
        {
            string? pasted = await readClipboard();
            if (!string.IsNullOrEmpty(pasted) && original == (Text, SelectionStart, SelectionEnd, IsFocused)
                && TopLevel.GetTopLevel(this) == root && !IsReadOnly && IsEffectivelyEnabled)
            {
                InsertInput(pasted[..GetAcceptedLength(pasted, RejectOversizedPaste)]);
            }
        }
        catch (Exception ex)
        {
            ClientDiagnostics.Log.UnexpectedFailure(nameof(PasteAsync), ex.GetType().Name, ex.HResult);
        }
    }

    private int GetAcceptedLength(string input, bool rejectOversized)
    {
        string text = Text ?? string.Empty;
        var selection = (Math.Min(SelectionStart, SelectionEnd), Math.Max(SelectionStart, SelectionEnd));
        if (rejectOversized && input.AsSpan().ContainsAny(NonLiteralPasteCharacters))
        {
            return 0;
        }

        if (FitsInput(input, text, selection))
        {
            return input.Length;
        }

        return rejectOversized ? 0 : GetFittingPrefix(input, text, selection);
    }

    private int GetFittingPrefix(string input, string text, (int Start, int End) selection)
    {
        int length = 0;
        while (length < input.Length)
        {
            int next = length + StringInfo.GetNextTextElementLength(input.AsSpan(length));
            if (!FitsInput(input.AsSpan(0, next), text, selection))
            {
                break;
            }

            length = next;
        }

        return length;
    }
}

using System;
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.VisualTree;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.Controls;

public sealed class ChatTextBox : LimitedTextBox
{
    private const char DeleteControl = '\u007f';

    public static readonly StyledProperty<ICommand?> SendCommandProperty =
        AvaloniaProperty.Register<ChatTextBox, ICommand?>(nameof(SendCommand));

    public ChatTextBox()
    {
        AcceptsReturn = true;
        MaxLines = 1;
        MaxLength = MatchChatRules.MaximumInputLength;
        ScrollViewer.SetHorizontalScrollBarVisibility(this, ScrollBarVisibility.Hidden);
    }

    public ICommand? SendCommand
    {
        get => GetValue(SendCommandProperty);
        set => SetValue(SendCommandProperty, value);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key != Key.Enter)
        {
            base.OnKeyDown(e);
        }
        else if (string.IsNullOrEmpty(this.FindDescendantOfType<TextPresenter>()?.PreeditText))
        {
            e.Handled = true;
            if (e.KeyModifiers == KeyModifiers.None && SendCommand?.CanExecute(null) == true)
            {
                SendCommand.Execute(null);
            }
        }
    }

    protected override bool FitsInput(ReadOnlySpan<char> input, string text, (int Start, int End) selection)
    {
        return base.FitsInput(input, text, selection)
            && MatchChatRules.Validate(string.Concat(text.AsSpan(0, selection.Start), input,
                text.AsSpan(selection.End))).Length is <= MatchChatRules.MaximumLength;
    }

    protected override void InsertInput(string input)
    {
        if (input.Contains(DeleteControl))
        {
            // Preserve DEL so the chat validator can reject it before sending.
            string text = Text ?? string.Empty;
            int start = Math.Min(SelectionStart, SelectionEnd);
            int end = Math.Max(SelectionStart, SelectionEnd);
            SetCurrentValue(TextProperty, string.Concat(text.AsSpan(0, start), input, text.AsSpan(end)));
            SetCurrentValue(CaretIndexProperty, start + input.Length);
        }
        else
        {
            base.InsertInput(input);
        }
    }
}

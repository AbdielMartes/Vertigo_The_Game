using System;
using System.Collections.ObjectModel;
using System.Linq;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Presentation;

internal sealed class ChatTimeline
{
    private long _discardedSequence;

    internal ObservableCollection<MatchChatRow> Rows { get; } = new();

    internal void Receive(LobbyChatMessage message, string? notice = null)
    {
        long sequence = message.TimelineOrder > 0 ? message.TimelineOrder : message.Sequence;
        if (IsNewMessage(message, sequence))
        {
            Add(MatchChatRow.FromMessage(message, sequence, notice));
        }
    }

    internal void Add(MatchChatRow row)
    {
        Rows.Insert(FindInsertionIndex(row), row);
        if (Rows.Count > LobbyChatMessage.MaximumHistoryLength)
        {
            _discardedSequence = Math.Max(_discardedSequence, Rows[0].Sequence);
            Rows.RemoveAt(0);
        }
    }

    internal void Clear()
    {
        _discardedSequence = 0;
        Rows.Clear();
    }

    private bool IsNewMessage(LobbyChatMessage message, long sequence)
    {
        bool isNew;
        if (sequence > 0)
        {
            isNew = sequence > _discardedSequence && Rows.All(row => row.Sequence != sequence);
        }
        else
        {
            isNew = Rows.All(row => row.IsNotice || row.Sequence > 0 || row.SentAt != message.SentAt
                || row.SenderId != message.SenderId || row.Sender != message.SenderUsername || row.Text
                    != message.Text);
        }

        return isNew;
    }

    private int FindInsertionIndex(MatchChatRow row)
    {
        int index = Rows.Count;
        if (row.Sequence > 0)
        {
            for (int current = 0; current < Rows.Count && index == Rows.Count; current++)
            {
                if (Rows[current].Sequence > row.Sequence)
                {
                    index = current;
                }
            }
        }
        else
        {
            while (index > 0 && Rows[index - 1].SentAt > row.SentAt)
            {
                index--;
            }
        }

        return index;
    }
}

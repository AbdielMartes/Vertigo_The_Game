using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Matches;

public sealed class ChatTimelineTests
{
    [Fact]
    public void Receive_OutOfOrderAndDuplicateCallbacks_UsesServerSequence()
    {
        ChatTimeline timeline = new();
        timeline.Receive(Message(3));
        timeline.Receive(Message(1));
        timeline.Add(MatchChatRow.Blocked("Ana", "Mensaje bloqueado"));
        timeline.Receive(Message(4));
        timeline.Receive(Message(2));
        timeline.Receive(Message(4));

        Assert.Equal(new long[] { 1, 2, 3, 4 }, timeline.Rows
            .Where(row => !row.IsNotice).Select(row => row.Sequence));
        Assert.Single(timeline.Rows, row => row.IsNotice);
    }

    [Fact]
    public void Receive_AfterHistoryWasTrimmed_IgnoresOldSequenceUntilReset()
    {
        ChatTimeline timeline = new();
        for (int sequence = 1; sequence <= 101; sequence++)
        {
            timeline.Receive(Message(sequence));
        }

        timeline.Receive(Message(1));
        Assert.Equal(100, timeline.Rows.Count);
        Assert.Equal(2, timeline.Rows[0].Sequence);

        timeline.Clear();
        timeline.Receive(Message(1));

        Assert.Equal(1, Assert.Single(timeline.Rows).Sequence);
    }

    [Fact]
    public void Receive_LegacyCallback_UsesSenderAndTimestampToIdentifyReplays()
    {
        ChatTimeline timeline = new();
        LobbyChatMessage first = Message(0);
        LobbyChatMessage other = Message(0);
        other.SentAt = first.SentAt;
        timeline.Receive(first);
        timeline.Receive(other);
        timeline.Receive(first);

        Assert.Equal(2, timeline.Rows.Count);
    }

    private static LobbyChatMessage Message(long sequence)
    {
        return new LobbyChatMessage
        {
            SenderId = Guid.NewGuid(), SenderUsername = "Ana", Sequence = sequence, Text = "Hola",
            SentAt = DateTime.UnixEpoch.AddMinutes(-sequence)
        };
    }
}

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
    }

    [Fact]
    public void Receive_OutOfOrderAndDuplicateCallbacks_RetainsOneModerationNotice()
    {
        ChatTimeline timeline = new();
        timeline.Receive(Message(3));
        timeline.Receive(Message(1));
        timeline.Add(MatchChatRow.Blocked("Ana", "Mensaje bloqueado"));
        timeline.Receive(Message(4));
        timeline.Receive(Message(2));
        timeline.Receive(Message(4));

        Assert.Single(timeline.Rows, row => row.IsNotice);
    }

    [Fact]
    public void Receive_AfterHistoryWasTrimmed_MatchesRows()
    {
        ChatTimeline timeline = new();
        for (int sequence = 1; sequence <= 101; sequence++)
        {
            timeline.Receive(Message(sequence));
        }

        timeline.Receive(Message(1));

        Assert.Equal(100, timeline.Rows.Count);
    }

    [Fact]
    public void Receive_AfterHistoryWasTrimmed_MatchesSequence()
    {
        ChatTimeline timeline = new();
        for (int sequence = 1; sequence <= 101; sequence++)
        {
            timeline.Receive(Message(sequence));
        }

        timeline.Receive(Message(1));

        Assert.Equal(2, timeline.Rows[0].Sequence);
    }

    [Fact]
    public void Receive_AfterHistoryWasTrimmed_MatchesSingleSequence()
    {
        ChatTimeline timeline = new();
        for (int sequence = 1; sequence <= 101; sequence++)
        {
            timeline.Receive(Message(sequence));
        }

        timeline.Receive(Message(1));

        timeline.Clear();
        timeline.Receive(Message(1));

        Assert.Equal(1, timeline.Rows.First().Sequence);
    }

    [Fact]
    public void Receive_AfterHistoryWasTrimmed_HasOneRows()
    {
        ChatTimeline timeline = new();
        for (int sequence = 1; sequence <= 101; sequence++)
        {
            timeline.Receive(Message(sequence));
        }

        timeline.Receive(Message(1));

        timeline.Clear();
        timeline.Receive(Message(1));

        Assert.Single(timeline.Rows);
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

    [Fact]
    public void Receive_ReplayedParticipantHistory_DoesNotDuplicateChatRows()
    {
        ChatTimeline timeline = new();
        LobbyChatMessage participant = Message(0);
        participant.TimelineOrder = 1;
        LobbyChatMessage chat = Message(1);
        chat.TimelineOrder = 2;

        timeline.Receive(chat);
        timeline.Receive(participant, "Ana ingresó a la sala.");
        timeline.Receive(participant, "Ana ingresó a la sala.");

        Assert.Equal(new[] { (1L, true), (2L, false) },
            timeline.Rows.Select(row => (row.Sequence, row.IsParticipantEvent)));
    }

    [Theory]
    [InlineData("Mensaje bloqueado", false)]
    [InlineData("Message blocked", false)]
    [InlineData("Mensaje bloqueado", true)]
    [InlineData("Message blocked", true)]
    public void Add_SameNoticeText_OnlyModerationFaultCreatesNotice(string text, bool isModerated)
    {
        ChatTimeline timeline = new();
        LobbyChatMessage chat = Message(1);
        chat.Text = text;

        if (isModerated)
        {
            timeline.Add(MatchChatRow.Blocked(chat.SenderUsername, text));
        }
        else
        {
            timeline.Receive(chat);
        }

        Assert.Equal(new[] { (text, isModerated) }, timeline.Rows.Select(row => (row.Text, row.IsNotice)));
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

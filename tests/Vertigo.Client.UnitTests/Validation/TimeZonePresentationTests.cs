using Vertigo.Client.Core.Sessions;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Validation;

public sealed class TimeZonePresentationTests
{
    private static readonly DateTimeOffset DecemberInstant = new(2026, 12, 4, 0, 30, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("America/Mexico_City", "Central Standard Time (Mexico)", "18:30", 3)]
    [InlineData("America/Argentina/Buenos_Aires", "Argentina Standard Time", "21:30", 3)]
    [InlineData("UTC", "UTC", "00:30", 4)]
    public void ChatPresentationAndDeadlines_UseTheSameInstantInEveryZone(string iana, string windows,
        string expectedTime, int expectedDay)
    {
        TimeZoneInfo zone = ResolveZone(iana, windows);
        TestClock clock = new(zone);
        Assert.Equal(expectedTime, MatchChatRow.FormatTime(DecemberInstant.UtcDateTime, zone));
        Assert.Equal(expectedDay, clock.GetLocalNow().Day);
        Assert.Equal(DecemberInstant, clock.GetLocalNow().ToUniversalTime());

        PlayerSession session = new(clock);
        DateTimeOffset expiry = DecemberInstant.AddSeconds(30);
        session.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "prueba", Token = "fixture", ExpiresAt = expiry.UtcDateTime
        });
        MatchTurnClock turn = new(clock);
        turn.SetDeadline(expiry, DecemberInstant);
        clock.Elapsed = TimeSpan.FromSeconds(29);
        Assert.True(session.IsAuthenticated);
        Assert.Equal(1, turn.GetRemainingSeconds());
        clock.Elapsed = TimeSpan.FromSeconds(30);
        Assert.False(session.IsAuthenticated);
        Assert.Equal(0, turn.GetRemainingSeconds());
    }

    [Fact]
    public void FallBack_RepeatingLocalClockDoesNotReorderChat()
    {
        TimeZoneInfo zone = ResolveZone("America/New_York", "Eastern Standard Time");
        DateTime first = new(2026, 11, 1, 5, 55, 0, DateTimeKind.Utc);
        DateTime second = first.AddMinutes(10);
        Assert.Equal("01:55", MatchChatRow.FormatTime(first, zone));
        Assert.Equal("01:05", MatchChatRow.FormatTime(second, zone));

        ChatTimeline timeline = new();
        timeline.Receive(new LobbyChatMessage { SentAt = second, Sequence = 2, Text = "Segundo" });
        timeline.Receive(new LobbyChatMessage { SentAt = first, Sequence = 1, Text = "Primero" });
        Assert.Equal(new[] { first, second }, timeline.Rows.Select(row => row.SentAt));
    }

    private static TimeZoneInfo ResolveZone(string iana, string windows) =>
        TimeZoneInfo.TryFindSystemTimeZoneById(iana, out TimeZoneInfo? zone) ? zone : TimeZoneInfo.FindSystemTimeZoneById(windows);

    private sealed class TestClock(TimeZoneInfo zone) : TimeProvider
    {
        internal TimeSpan Elapsed { get; set; }
        public override TimeZoneInfo LocalTimeZone => zone;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Elapsed.Ticks;
        public override DateTimeOffset GetUtcNow() => DecemberInstant + Elapsed;
    }
}

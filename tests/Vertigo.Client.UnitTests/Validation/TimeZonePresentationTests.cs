using Vertigo.Client.Core.Sessions;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UnitTests.Validation;

public sealed class TimeZonePresentationTests
{
    private static readonly DateTimeOffset DecemberInstant = new(2026, 12, 4, 0, 30, 0, TimeSpan.Zero);

    [Theory]
    [InlineData("America/Mexico_City", "Central Standard Time (Mexico)", "03 18:30")]
    [InlineData("America/Argentina/Buenos_Aires", "Argentina Standard Time", "03 21:30")]
    [InlineData("UTC", "UTC", "04 00:30")]
    public void ChatPresentationAndDeadlines_DifferentTimeZones_MatchesLocalDay(string iana, string windows,
        string expectedLocal)
    {
        TimeZoneInfo zone = ResolveZone(iana, windows);
        TestClock clock = new(zone);
        string localDay = clock.GetLocalNow().Day.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
        string chatTime = MatchChatRow.FormatTime(DecemberInstant.UtcDateTime, zone);

        Assert.Equal(expectedLocal, localDay + " " + chatTime);
    }

    [Theory]
    [InlineData("America/Mexico_City", "Central Standard Time (Mexico)")]
    [InlineData("America/Argentina/Buenos_Aires", "Argentina Standard Time")]
    [InlineData("UTC", "UTC")]
    public void ChatPresentationAndDeadlines_DifferentTimeZones_MatchesToUniversalTime(string iana, string windows)
    {
        TimeZoneInfo zone = ResolveZone(iana, windows);
        TestClock clock = new(zone);
        _ = clock.GetLocalNow().Day.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
        _ = MatchChatRow.FormatTime(DecemberInstant.UtcDateTime, zone);

        Assert.Equal(DecemberInstant, clock.GetLocalNow().ToUniversalTime());
    }

    [Theory]
    [InlineData("America/Mexico_City", "Central Standard Time (Mexico)")]
    [InlineData("America/Argentina/Buenos_Aires", "Argentina Standard Time")]
    [InlineData("UTC", "UTC")]
    public void ChatPresentationAndDeadlines_DifferentTimeZones_ConfirmsIsAuthenticated(string iana, string windows)
    {
        TimeZoneInfo zone = ResolveZone(iana, windows);
        TestClock clock = new(zone);
        _ = clock.GetLocalNow().Day.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
        _ = MatchChatRow.FormatTime(DecemberInstant.UtcDateTime, zone);
        _ = clock.GetLocalNow().ToUniversalTime();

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
    }

    [Theory]
    [InlineData("America/Mexico_City", "Central Standard Time (Mexico)")]
    [InlineData("America/Argentina/Buenos_Aires", "Argentina Standard Time")]
    [InlineData("UTC", "UTC")]
    public void ChatPresentationAndDeadlines_DifferentTimeZones_MatchesGetRemainingSeconds(string iana, string windows)
    {
        TimeZoneInfo zone = ResolveZone(iana, windows);
        TestClock clock = new(zone);
        _ = clock.GetLocalNow().Day.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
        _ = MatchChatRow.FormatTime(DecemberInstant.UtcDateTime, zone);
        _ = clock.GetLocalNow().ToUniversalTime();

        PlayerSession session = new(clock);
        DateTimeOffset expiry = DecemberInstant.AddSeconds(30);
        session.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "prueba", Token = "fixture", ExpiresAt = expiry.UtcDateTime
        });
        MatchTurnClock turn = new(clock);
        turn.SetDeadline(expiry, DecemberInstant);
        clock.Elapsed = TimeSpan.FromSeconds(29);

        Assert.Equal(1, turn.GetRemainingSeconds());
    }

    [Theory]
    [InlineData("America/Mexico_City", "Central Standard Time (Mexico)")]
    [InlineData("America/Argentina/Buenos_Aires", "Argentina Standard Time")]
    [InlineData("UTC", "UTC")]
    public void ChatPresentationAndDeadlines_DifferentTimeZones_RejectsIsAuthenticated(string iana, string windows)
    {
        TimeZoneInfo zone = ResolveZone(iana, windows);
        TestClock clock = new(zone);
        _ = clock.GetLocalNow().Day.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
        _ = MatchChatRow.FormatTime(DecemberInstant.UtcDateTime, zone);
        _ = clock.GetLocalNow().ToUniversalTime();

        PlayerSession session = new(clock);
        DateTimeOffset expiry = DecemberInstant.AddSeconds(30);
        session.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "prueba", Token = "fixture", ExpiresAt = expiry.UtcDateTime
        });
        MatchTurnClock turn = new(clock);
        turn.SetDeadline(expiry, DecemberInstant);
        clock.Elapsed = TimeSpan.FromSeconds(29);
        _ = turn.GetRemainingSeconds();
        clock.Elapsed = TimeSpan.FromSeconds(30);

        Assert.False(session.IsAuthenticated);
    }

    [Theory]
    [InlineData("America/Mexico_City", "Central Standard Time (Mexico)")]
    [InlineData("America/Argentina/Buenos_Aires", "Argentina Standard Time")]
    [InlineData("UTC", "UTC")]
    public void ChatPresentationAndDeadlines_DifferentTimeZones_MatchesTurnGetRemainingSeconds(
        string iana, string windows)
    {
        TimeZoneInfo zone = ResolveZone(iana, windows);
        TestClock clock = new(zone);
        _ = clock.GetLocalNow().Day.ToString("D2", System.Globalization.CultureInfo.InvariantCulture);
        _ = MatchChatRow.FormatTime(DecemberInstant.UtcDateTime, zone);
        _ = clock.GetLocalNow().ToUniversalTime();

        PlayerSession session = new(clock);
        DateTimeOffset expiry = DecemberInstant.AddSeconds(30);
        session.SetSession(new UserSession
        {
            PlayerId = Guid.NewGuid(), Username = "prueba", Token = "fixture", ExpiresAt = expiry.UtcDateTime
        });
        MatchTurnClock turn = new(clock);
        turn.SetDeadline(expiry, DecemberInstant);
        clock.Elapsed = TimeSpan.FromSeconds(29);
        _ = turn.GetRemainingSeconds();
        clock.Elapsed = TimeSpan.FromSeconds(30);

        Assert.Equal(0, turn.GetRemainingSeconds());
    }

    [Fact]
    public void FallBack_RepeatingLocalClock_MatchesFormatTime()
    {
        TimeZoneInfo zone = ResolveZone("America/New_York", "Eastern Standard Time");
        DateTime first = new(2026, 11, 1, 5, 55, 0, DateTimeKind.Utc);
        _ = first.AddMinutes(10);

        Assert.Equal("01:55", MatchChatRow.FormatTime(first, zone));
    }

    [Fact]
    public void FallBack_RepeatingLocalClock_MatchesMatchChatRowFormatTime()
    {
        TimeZoneInfo zone = ResolveZone("America/New_York", "Eastern Standard Time");
        DateTime first = new(2026, 11, 1, 5, 55, 0, DateTimeKind.Utc);
        DateTime second = first.AddMinutes(10);
        _ = MatchChatRow.FormatTime(first, zone);

        Assert.Equal("01:05", MatchChatRow.FormatTime(second, zone));
    }

    [Fact]
    public void FallBack_RepeatingLocalClock_MatchesRows()
    {
        TimeZoneInfo zone = ResolveZone("America/New_York", "Eastern Standard Time");
        DateTime first = new(2026, 11, 1, 5, 55, 0, DateTimeKind.Utc);
        DateTime second = first.AddMinutes(10);
        _ = MatchChatRow.FormatTime(first, zone);
        _ = MatchChatRow.FormatTime(second, zone);

        ChatTimeline timeline = new();
        timeline.Receive(new LobbyChatMessage { SentAt = second, Sequence = 2, Text = "Segundo" });
        timeline.Receive(new LobbyChatMessage { SentAt = first, Sequence = 1, Text = "Primero" });

        Assert.Equal(new[] { first, second }, timeline.Rows.Select(row => row.SentAt));
    }

    private static TimeZoneInfo ResolveZone(string iana, string windows)
    {
        return TimeZoneInfo.TryFindSystemTimeZoneById(iana, out TimeZoneInfo? zone) ? zone : TimeZoneInfo
            .FindSystemTimeZoneById(windows);
    }

    private sealed class TestClock(TimeZoneInfo zone) : TimeProvider
    {
        internal TimeSpan Elapsed { get; set; }
        public override TimeZoneInfo LocalTimeZone => zone;
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp()
        {
            return Elapsed.Ticks;
        }
        public override DateTimeOffset GetUtcNow()
        {
            return DecemberInstant + Elapsed;
        }
    }
}

namespace Vertigo.Client.Reconnection.Smoke;

internal static class SmokeTiming
{
    internal static readonly TimeSpan ObservationTimeout = TimeSpan.FromSeconds(10);
    internal static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(100);
    internal static readonly TimeSpan StaleChannelCloseGrace = TimeSpan.FromMilliseconds(500);
}

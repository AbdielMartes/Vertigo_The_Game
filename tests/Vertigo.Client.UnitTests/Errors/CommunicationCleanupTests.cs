using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.ServiceModel.Channels;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UnitTests.Errors;

public sealed class CommunicationCleanupTests
{
    [Fact]
    public void CloseChannelAndFactory_ChannelCloseAndAbortFail_MatchesCloses()
    {
        using CleanupEvents events = new();
        StubCommunication channel = new() { HasFailure = true };
        StubCommunication factory = new();
        channel.Open();
        factory.Open();

        CommunicationCleanup.CloseChannelAndFactory(channel, factory);

        Assert.Equal(1, channel.Closes);
    }

    [Fact]
    public void CloseChannelAndFactory_ChannelCloseAndAbortFail_ConfirmsAborts()
    {
        using CleanupEvents events = new();
        StubCommunication channel = new() { HasFailure = true };
        StubCommunication factory = new();
        channel.Open();
        factory.Open();

        CommunicationCleanup.CloseChannelAndFactory(channel, factory);

        Assert.True(channel.Aborts > 0);
    }

    [Fact]
    public void CloseChannelAndFactory_ChannelCloseAndAbortFail_MatchesFactoryCloses()
    {
        using CleanupEvents events = new();
        StubCommunication channel = new() { HasFailure = true };
        StubCommunication factory = new();
        channel.Open();
        factory.Open();

        CommunicationCleanup.CloseChannelAndFactory(channel, factory);

        Assert.Equal(1, factory.Closes);
    }

    [Fact]
    public void CloseChannelAndFactory_ChannelCloseAndAbortFail_RetainsFailures()
    {
        using CleanupEvents events = new();
        StubCommunication channel = new() { HasFailure = true };
        StubCommunication factory = new();
        channel.Open();
        factory.Open();

        CommunicationCleanup.CloseChannelAndFactory(channel, factory);

        Assert.NotEmpty(events.Failures);
    }

    [Fact]
    public void CloseChannelAndFactory_ChannelCloseAndAbortFail_ExcludesFailures()
    {
        using CleanupEvents events = new();
        StubCommunication channel = new() { HasFailure = true };
        StubCommunication factory = new();
        channel.Open();
        factory.Open();

        CommunicationCleanup.CloseChannelAndFactory(channel, factory);

        Assert.DoesNotContain(events.Failures,
            payload => payload.Contains(StubCommunication.Secret, StringComparison.Ordinal));
    }

    private sealed class CleanupEvents : EventListener
    {
        public ConcurrentQueue<string> Failures { get; } = new();

        protected override void OnEventSourceCreated(EventSource eventSource)
        {
            if (eventSource.Name == "Vertigo-Client")
            {
                EnableEvents(eventSource, EventLevel.Warning);
            }
        }

        protected override void OnEventWritten(EventWrittenEventArgs eventData)
        {
            if (eventData.EventId == 3102 && eventData.Payload is { } values
                && values.Contains(nameof(StubCleanupException)))
            {
                Failures.Enqueue(string.Join(" ", values));
            }
        }
    }

    private sealed class StubCleanupException(string message) : Exception(message);

    private sealed class StubCommunication : CommunicationObject
    {
        public const string Secret = "FAKE_CLIENT_SESSION_TOKEN_398";
        public bool HasFailure { get; init; }
        public int Closes { get; private set; }
        public int Aborts { get; private set; }

        protected override TimeSpan DefaultCloseTimeout => TimeSpan.FromSeconds(1);

        protected override TimeSpan DefaultOpenTimeout => TimeSpan.FromSeconds(1);

        protected override void OnClose(TimeSpan timeout)
        {
            Closes++;
            if (HasFailure)
            {
                throw new StubCleanupException(Secret);
            }
        }

        protected override void OnAbort()
        {
            Aborts++;
            if (HasFailure)
            {
                throw new StubCleanupException(Secret);
            }
        }

        protected override void OnOpen(TimeSpan timeout)
        {
        }

        protected override IAsyncResult OnBeginOpen(TimeSpan timeout, AsyncCallback callback, object state)
        {
            throw new NotSupportedException();
        }

        protected override void OnEndOpen(IAsyncResult result)
        {
            throw new NotSupportedException();
        }

        protected override IAsyncResult OnBeginClose(TimeSpan timeout, AsyncCallback callback, object state)
        {
            throw new NotSupportedException();
        }

        protected override void OnEndClose(IAsyncResult result)
        {
            throw new NotSupportedException();
        }
    }
}

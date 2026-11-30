using System.Collections.Concurrent;
using System.Diagnostics.Tracing;
using System.ServiceModel;
using System.ServiceModel.Channels;
using Vertigo.Client.Networking.Transport;

namespace Vertigo.Client.UnitTests.Errors;

public sealed class CommunicationCleanupTests
{
    [Fact]
    public void CloseChannelAndFactory_ChannelCloseAndAbortFail_StillClosesFactory()
    {
        using CleanupEvents events = new();
        StubCommunication channel = new() { ShouldFail = true };
        StubCommunication factory = new();
        channel.Open();
        factory.Open();

        CommunicationCleanup.CloseChannelAndFactory(channel, factory);

        Assert.Equal(1, channel.Closes);
        Assert.True(channel.Aborts > 0);
        Assert.Equal(1, factory.Closes);
        Assert.NotEmpty(events.Failures);
        Assert.All(events.Failures, payload => Assert.DoesNotContain(StubCommunication.Secret, payload));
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
        public bool ShouldFail { get; init; }
        public int Closes { get; private set; }
        public int Aborts { get; private set; }

        protected override TimeSpan DefaultCloseTimeout => TimeSpan.FromSeconds(1);

        protected override TimeSpan DefaultOpenTimeout => TimeSpan.FromSeconds(1);

        protected override void OnClose(TimeSpan timeout)
        {
            Closes++;
            if (ShouldFail)
            {
                throw new StubCleanupException(Secret);
            }
        }

        protected override void OnAbort()
        {
            Aborts++;
            if (ShouldFail)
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

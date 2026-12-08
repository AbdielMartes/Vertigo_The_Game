using System.ServiceModel;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Transport;

internal sealed class PersistentDuplexChannel<TService, TCallback>
    where TService : class
    where TCallback : class
{
    private readonly object _gate = new();
    private readonly IClientTransportSource _transport;
    private readonly string _path;
    private readonly Func<long?, TCallback> _createCallback;
    private readonly Action<TCallback>? _onConnectionLost;
    private Entry? _current;
    private Opening? _opening;
    private bool _disposed;

    public PersistentDuplexChannel(IClientTransportSource transport,
        (string Path, Func<long?, TCallback> CreateCallback, Action<TCallback>? OnConnectionLost) callbacks)
    {
        _transport = transport;
        _path = callbacks.Path;
        _createCallback = callbacks.CreateCallback;
        _onConnectionLost = callbacks.OnConnectionLost;
    }

    public TService? ReadChannel()
    {
        Entry? entry = Volatile.Read(ref _current);
        return entry is not null && !IsUnusable(entry.Channel) ? entry.Channel : null;
    }

    public bool IsCurrentOrigin(TCallback origin)
    {
        Entry? entry = Volatile.Read(ref _current);
        return entry is not null && ReferenceEquals(entry.Callback, origin)
            && (entry.Generation is null || (_transport is ActiveServerConnection active
                && active.IsCurrent(entry.Generation)));
    }

    public TResult Invoke<TResult>(TransportOperation lease, Func<TService, TResult> operation, string name)
    {
        lease.EnsureAvailable();
        TService? channel = null;
        TResult result;
        try
        {
            channel = GetChannel(lease);
            result = operation(channel);
        }
        catch (FaultException<ServiceFault> ex) when (ex.Detail.ErrorCode == ServiceErrorCodes.DependencyUnavailable)
        {
            lease.ObserveFailure(FailureKind.DependencyUnavailable, isDuplex: true);
            throw;
        }
        catch (Exception ex) when (ex is not FaultException)
        {
            FailureKind failure = ClientDiagnostics.Log.RecordFailure(name, ex);
            if (channel is not null && failure != FailureKind.Unexpected)
            {
                Abort(channel);
            }

            throw;
        }

        return result;
    }

    public TService GetChannel(TransportOperation lease)
    {
        Entry? existing;
        Opening? reservation = null;
        lock (_gate)
        {
            while (_opening is not null && !_disposed)
            {
                Monitor.Wait(_gate);
            }

            ValidateLease(lease);
            existing = _current;
            if (existing is null || existing.Generation != lease.SessionGeneration || IsUnusable(existing.Channel))
            {
                Volatile.Write(ref _current, null);
                reservation = new Opening(lease.SessionGeneration);
                _opening = reservation;
            }
        }

        if (reservation is not null)
        {
            existing = OpenAndPublish(lease, reservation, existing);
        }

        return existing?.Channel ?? throw new InvalidOperationException("No duplex channel was selected.");
    }

    public void Disconnect(long? generation, Action? onDetached = null)
    {
        Detach(generation, onDetached, disposing: false);
    }

    public void Shutdown(Action? onDetached = null)
    {
        Detach(null, onDetached, disposing: true);
    }

    public void Abort(TService channel)
    {
        CommunicationCleanup.Abort((ICommunicationObject)channel);
        Entry? detached = null;
        lock (_gate)
        {
            if (_current is { } entry && ReferenceEquals(entry.Channel, channel))
            {
                detached = entry;
                Volatile.Write(ref _current, null);
            }
        }

        CommunicationCleanup.Abort(detached?.Factory);
    }

    private void Detach(long? generation, Action? onDetached, bool disposing)
    {
        Entry? previous = null;
        bool detached = false;
        lock (_gate)
        {
            bool matches = generation is null || _current?.Generation == generation
                || _opening?.Generation == generation;
            if (!_disposed && matches)
            {
                _disposed = disposing;
                previous = _current;
                Volatile.Write(ref _current, null);
                if (_opening is not null)
                {
                    _opening.IsCancelled = true;
                }

                detached = true;
                Monitor.PulseAll(_gate);
            }
        }

        if (detached)
        {
            try
            {
                onDetached?.Invoke();
            }
            finally
            {
                CommunicationCleanup.CloseChannelAndFactory(previous?.Channel as ICommunicationObject,
                    previous?.Factory);
            }
        }
    }

    private Entry OpenAndPublish(TransportOperation lease, Opening reservation, Entry? previous)
    {
        Entry? candidate = null;
        bool published = false;
        try
        {
            candidate = Open(lease);
            lock (_gate)
            {
                ValidateLease(lease);
                if (reservation.IsCancelled)
                {
                    throw new ClientTransportConfigurationException("The duplex channel was replaced while opening.");
                }

                if (IsUnusable(candidate.Channel))
                {
                    throw new CommunicationException("The duplex channel closed while opening.");
                }

                Volatile.Write(ref _current, candidate);
                published = true;
            }
        }
        finally
        {
            lock (_gate)
            {
                _opening = null;
                Monitor.PulseAll(_gate);
            }

            if (!published)
            {
                AbortEntry(candidate);
            }

            AbortEntry(previous);
        }

        return candidate;
    }

    private void ValidateLease(TransportOperation lease)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (lease.SessionGeneration is long generation && _transport is ActiveServerConnection active
            && !active.IsCurrent(generation))
        {
            throw new ClientTransportConfigurationException("The session changed before opening the channel.");
        }
    }

    private Entry Open(TransportOperation lease)
    {
        TCallback callback = _createCallback(lease.SessionGeneration);
        IClientNetTcpTransport transport = lease.Transport;
        NetTcpBinding binding = transport.CreateBinding();
        EndpointAddress endpoint = transport.CreateEndpoint(_path);
        DuplexChannelFactory<TService> factory = new(new InstanceContext(callback), binding, endpoint);
        TService? channel = null;
        bool opened = false;
        try
        {
            transport.ConfigureFactory(factory);
            channel = factory.CreateChannel();
            TrackTermination((ICommunicationObject)channel, callback);
            opened = true;
        }
        finally
        {
            if (!opened)
            {
                CommunicationCleanup.Abort(channel as ICommunicationObject);
                CommunicationCleanup.Abort(factory);
            }
        }

        return new Entry(channel, callback, factory) { Generation = lease.SessionGeneration };
    }

    private void TrackTermination(ICommunicationObject channel, TCallback callback)
    {
        int ended = 0;
        channel.Faulted += HandleChannelClosedOrFaulted;
        channel.Closed += HandleChannelClosedOrFaulted;

        void HandleChannelClosedOrFaulted(object? sender, EventArgs e)
        {
            if (Interlocked.Exchange(ref ended, 1) == 0 && IsCurrentOrigin(callback))
            {
                ClientDiagnostics.Log.ChannelChanged(typeof(TService).Name, "ConnectionLost");
                _onConnectionLost?.Invoke(callback);
            }
        }
    }

    private static void AbortEntry(Entry? entry)
    {
        CommunicationCleanup.Abort(entry?.Channel as ICommunicationObject);
        CommunicationCleanup.Abort(entry?.Factory);
    }

    private static bool IsUnusable(TService channel)
    {
        return ((ICommunicationObject)channel).State is CommunicationState.Faulted
            or CommunicationState.Closing or CommunicationState.Closed;
    }

    private sealed record Entry(TService Channel, TCallback Callback, DuplexChannelFactory<TService> Factory)
    {
        public long? Generation { get; init; }
    }

    private sealed class Opening(long? generation)
    {
        public long? Generation { get; } = generation;
        public bool IsCancelled { get; set; }
    }
}

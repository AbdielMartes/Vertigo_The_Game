using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.ServiceModel;
using System.Text;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Transport;

public sealed class ActiveServerConnection : IClientTransportSource
{
    private static readonly TimeSpan AvailabilityRetryInterval = TimeSpan.FromSeconds(5);
    private readonly PlayerSession _sessions;
    private readonly TimeProvider _clock;
    private readonly IServerAvailabilityProbe _probe;
    private readonly Availability _transportAvailability = new("NetTCP");
    private readonly Availability _databaseAvailability = new("SQL");

    private readonly object _sync = new();
    private readonly Dictionary<string, ServerDestination> _issuedTokens = new(StringComparer.Ordinal);
    private ClientNetTcpTransport? _current;
    private ServerConnectionChange? _change;
    private int _calls;
    private int _access;
    private long _transportRevision;
    private bool _supervisesTransport;

    public event EventHandler? TransportOutageObserved;

    public FailureKind TransportFailure
    {
        get
        {
            lock (_sync)
            {
                return _transportAvailability.Failure;
            }
        }
    }

    public ServerDestination? Destination
    {
        get
        {
            lock (_sync)
            {
                return _current?.Destination;
            }
        }
    }

    public ActiveServerConnection(PlayerSession sessions, TimeProvider? clock = null,
        IServerAvailabilityProbe? probe = null)
    {
        _sessions = sessions;
        _clock = clock ?? TimeProvider.System;
        _probe = probe ?? new ServerAvailabilityProbe();
    }

    public bool IsLocalNetworkUnavailable()
    {
        return IsLocalNetworkUnavailable(Destination, NetworkInterface.GetIsNetworkAvailable);
    }

    internal static bool IsLocalNetworkUnavailable(ServerDestination? destination, Func<bool> isAvailable)
    {
        bool unavailable = false;
        if (destination is not null && !IsLoopback(destination.Host))
        {
            try
            {
                unavailable = !isAvailable();
            }
            catch (Exception ex) when (ex is NetworkInformationException or PlatformNotSupportedException)
            {
                unavailable = false;
            }
        }

        return unavailable;
    }

    public ServerConnectionChange? TryBeginChange()
    {
        ServerConnectionChange? change = null;
        lock (_sync)
        {
            if (_change is null && _calls == 0 && _access == 0 && !_sessions.IsAuthenticated && !_sessions.IsRetiring)
            {
                change = _change = new ServerConnectionChange(this);
            }
        }

        return change;
    }

    public TransportOperation? TryReserveAccess(string? resumptionToken = null)
    {
        return ReserveAccess(resumptionToken, allowExistingSession: false);
    }

    internal TransportOperation? TryReserveLogout()
    {
        return ReserveAccess(null, allowExistingSession: true);
    }

    public TransportOperation Acquire(string? sessionToken = null)
    {
        lock (_sync)
        {
            if (_current is null || _change is not null)
            {
                throw new ClientTransportConfigurationException("A verified server connection is required.");
            }

            long? generation = ValidateOperation(sessionToken);
            _calls++;
            return new TransportOperation(_current, ReleaseCall, generation)
            {
                Owner = this, TransportRevision = _transportRevision
            };
        }
    }

    internal void RememberToken(string token)
    {
        lock (_sync)
        {
            if (_current is { } current)
            {
                _issuedTokens[Fingerprint(token)] = current.Destination;
            }
        }
    }

    public void StartTransportSupervision()
    {
        lock (_sync)
        {
            _supervisesTransport = true;
        }
    }

    public void CheckTransport(CancellationToken cancellation)
    {
        ClientNetTcpTransport? transport;
        long revision;
        lock (_sync)
        {
            transport = _current;
            if (transport is null || _change is not null || _transportAvailability.IsChecking)
            {
                return;
            }

            _transportAvailability.IsChecking = true;
            revision = _transportRevision;
        }

        CheckTransport(transport, revision, cancellation);
    }

    private void CheckTransport(ClientNetTcpTransport transport, long revision, CancellationToken cancellation)
    {
        FailureKind? failure = null;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            ClientResult<bool> result = _probe.Check(transport, cancellation);
            cancellation.ThrowIfCancellationRequested();
            failure = result.IsSuccess
                ? (result.Value ? FailureKind.None : FailureKind.ProtocolFailure)
                : result.Failure;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            failure = CommunicationFailureClassifier.Classify(ex);
            if (failure == FailureKind.Unexpected)
            {
                ClientDiagnostics.Log.RecordUnexpectedFailure(nameof(CheckTransport), ex);
            }
        }
        finally
        {
            CompleteTransportCheck(transport, revision, cancellation.IsCancellationRequested ? null : failure);
        }
    }

    private void CompleteTransportCheck(ClientNetTcpTransport transport, long revision, FailureKind? failure)
    {
        lock (_sync)
        {
            if (!ReferenceEquals(transport, _current))
            {
                return;
            }

            _transportAvailability.IsChecking = false;
            if (failure is { } outcome && _change is null && revision == _transportRevision)
            {
                if (outcome == FailureKind.None)
                {
                    _transportRevision++;
                }

                if (outcome != _transportAvailability.Failure)
                {
                    _transportAvailability.Failure = outcome;
                    string state = outcome == FailureKind.None ? "Available" : outcome.ToString();
                    ClientDiagnostics.Log.ChannelChanged(_transportAvailability.Name, state);
                }
            }
        }
    }

    internal void Activate(ServerConnectionChange change, ClientNetTcpTransport transport)
    {
        lock (_sync)
        {
            if (!ReferenceEquals(_change, change))
            {
                throw new InvalidOperationException("The connection change has ended.");
            }

            _current = transport;
            _transportRevision++;
            _transportAvailability.Reset();
            _databaseAvailability.Reset();
        }
    }

    internal void EndChange(ServerConnectionChange change)
    {
        lock (_sync)
        {
            if (ReferenceEquals(_change, change))
            {
                _change = null;
            }
        }
    }

    internal long? FindGeneration(string token)
    {
        return _sessions.FindGeneration(token);
    }

    internal bool IsCurrent(long? generation)
    {
        return generation is long value && _sessions.IsCurrent(value);
    }

    internal void EnsureAvailable(TransportOperation lease, bool requiresDatabase)
    {
        CheckConfirmedOutage(lease, _transportAvailability, candidate => _probe.Check(candidate));
        if (requiresDatabase && !_sessions.IsGuest)
        {
            CheckConfirmedOutage(lease, _databaseAvailability, _probe.CheckDatabase);
        }
    }

    internal void ObserveFailure(TransportOperation lease, FailureKind failure, bool isDuplex)
    {
        bool wasTransportOutageObserved = false;
        lock (_sync)
        {
            if (!ReferenceEquals(lease.Transport, _current))
            {
                return;
            }

            if (failure == FailureKind.DependencyUnavailable)
            {
                ConfirmOutage(_databaseAvailability, failure);
            }
            else if (!isDuplex && failure == FailureKind.ServerUnreachable
                && lease.TransportRevision == _transportRevision)
            {
                wasTransportOutageObserved = ConfirmOutage(_transportAvailability, failure);
            }
        }

        if (wasTransportOutageObserved)
        {
            TransportOutageObserved?.Invoke(this, EventArgs.Empty);
        }
    }

    private void CheckConfirmedOutage(TransportOperation lease, Availability state,
        Func<IClientNetTcpTransport, ClientResult<bool>> probe)
    {
        FailureKind previous;
        lock (_sync)
        {
            previous = state.Failure;
            if (previous == FailureKind.None)
            {
                return;
            }

            if (state.IsChecking || _clock.GetUtcNow() < state.RetryAfter
                || (state == _transportAvailability && _supervisesTransport))
            {
                throw new ConfirmedOutage(previous);
            }

            state.IsChecking = true;
        }

        FailureKind remaining = previous;
        try
        {
            ClientResult<bool> result = probe(lease.Transport);
            remaining = result.IsSuccess
                ? (result.Value ? FailureKind.None : previous)
                : result.Failure;
        }
        finally
        {
            UpdateAvailability(lease, state, remaining);
        }

        if (remaining != FailureKind.None)
        {
            throw new ConfirmedOutage(remaining);
        }
    }

    private void UpdateAvailability(TransportOperation lease, Availability state, FailureKind remaining)
    {
        bool wasTransportOutageObserved = false;
        lock (_sync)
        {
            if (!ReferenceEquals(lease.Transport, _current))
            {
                return;
            }

            state.IsChecking = false;
            if (remaining == FailureKind.None)
            {
                state.Reset();
                ClientDiagnostics.Log.ChannelChanged(state.Name, "Available");
            }
            else
            {
                state.RetryAfter = _clock.GetUtcNow() + AvailabilityRetryInterval;
                if (state == _transportAvailability)
                {
                    state.Failure = remaining;
                }
                else if (IsConnectionFailure(remaining) && lease.TransportRevision == _transportRevision)
                {
                    wasTransportOutageObserved = ConfirmOutage(_transportAvailability, remaining);
                }
            }
        }

        if (wasTransportOutageObserved)
        {
            TransportOutageObserved?.Invoke(this, EventArgs.Empty);
        }
    }

    private static bool IsConnectionFailure(FailureKind failure)
    {
        return failure is FailureKind.ServerUnreachable or FailureKind.SecurityFailure or FailureKind.CertificateFailure
            or FailureKind.ServerIdentityFailure or FailureKind.ConfigurationFailure;
    }

    private bool ConfirmOutage(Availability state, FailureKind failure)
    {
        bool observed = state.Failure == FailureKind.None;
        if (observed)
        {
            if (state == _transportAvailability)
            {
                _transportRevision++;
            }

            state.Failure = failure;
            state.RetryAfter = _clock.GetUtcNow() + AvailabilityRetryInterval;
            ClientDiagnostics.Log.ChannelChanged(state.Name, failure.ToString());
        }

        return observed;
    }

    internal sealed class ConfirmedOutage(FailureKind failure) : Exception
    {
        internal FailureKind Failure { get; } = failure;
    }

    private sealed class Availability(string name)
    {
        internal string Name { get; } = name;
        internal FailureKind Failure { get; set; }
        internal DateTimeOffset RetryAfter { get; set; }
        internal bool IsChecking { get; set; }

        internal void Reset()
        {
            Failure = FailureKind.None;
            RetryAfter = default;
            IsChecking = false;
        }
    }

    private static bool IsLoopback(string host)
    {
        return string.Equals(host, "localhost", StringComparison.OrdinalIgnoreCase)
            || (IPAddress.TryParse(host, out IPAddress? address) && IPAddress.IsLoopback(address));
    }

    private TransportOperation? ReserveAccess(string? resumptionToken, bool allowExistingSession)
    {
        TransportOperation? reservation = null;
        lock (_sync)
        {
            if (_current is { } current && _change is null && !_sessions.IsRetiring
                && (allowExistingSession || !_sessions.IsAuthenticated)
                && CanResumeOn(current.Destination, resumptionToken))
            {
                _access++;
                reservation = new TransportOperation(current, ReleaseAccess) { TransportRevision = _transportRevision };
            }
        }

        return reservation;
    }

    private bool CanResumeOn(ServerDestination current, string? token)
    {
        return string.IsNullOrEmpty(token) || !_issuedTokens.TryGetValue(Fingerprint(token), out var destination)
            || destination == current;
    }

    private long? ValidateOperation(string? token)
    {
        if (token is null && _access == 0)
        {
            throw new ClientTransportConfigurationException("An access operation must be reserved first.");
        }

        long? generation = token is null ? null : _sessions.FindGeneration(token);
        if (token is not null && generation is null)
        {
            ServiceFault fault = new() { ErrorCode = ServiceErrorCodes.Unauthorized,
                MessageKey = ServiceMessageKeys.Unauthorized };
            throw new FaultException<ServiceFault>(fault, new FaultReason(fault.ErrorCode));
        }

        return generation;
    }

    private static string Fingerprint(string token)
    {
        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
    }

    private void ReleaseAccess()
    {
        lock (_sync)
        {
            _access--;
        }
    }

    private void ReleaseCall()
    {
        lock (_sync)
        {
            _calls--;
        }
    }
}

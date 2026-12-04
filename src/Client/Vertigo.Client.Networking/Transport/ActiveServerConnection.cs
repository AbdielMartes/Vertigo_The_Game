using System.Net;
using System.Net.NetworkInformation;
using System.Security.Cryptography;
using System.ServiceModel;
using System.Text;
using Vertigo.Client.Core.Sessions;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Transport;

public sealed class ActiveServerConnection : IClientTransportSource
{
    private readonly PlayerSession _sessions;

    private readonly object _sync = new();
    private readonly Dictionary<string, ServerDestination> _issuedTokens = new(StringComparer.Ordinal);
    private ClientNetTcpTransport? _current;
    private ServerConnectionChange? _change;
    private int _calls;
    private int _access;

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

    public ActiveServerConnection(PlayerSession sessions)
    {
        _sessions = sessions;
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
            return new TransportOperation(_current, ReleaseCall, generation);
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

    public void InvalidateVerification(TransportOperation operation)
    {
        lock (_sync)
        {
            if (_change is null && ReferenceEquals(_current, operation.Transport) && !_sessions.IsAuthenticated)
            {
                _current = null;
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
                reservation = new TransportOperation(current, ReleaseAccess);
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

using System.Net;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Testing;

namespace Vertigo.Client.UnitTests.Networking;

public sealed class RequestAvailabilityTests
{
    [Theory]
    [InlineData(FailureKind.DependencyUnavailable, FailureKind.DependencyUnavailable)]
    [InlineData(FailureKind.ServerUnreachable, FailureKind.ServerUnreachable)]
    public void Call_ConfirmedOutage_ReturnsOutageClassification(FailureKind outage, FailureKind expected)
    {
        ManualClock clock = new();
        ActiveServerConnection active = Connect(clock, new Probe());
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        lease.ObserveFailure(outage, isDuplex: false);
        ServiceCaller caller = new(active);

        ClientResult<bool> result = caller.Call<IAuthService, Action, bool>(ServiceEndpoints.AuthServicePath,
            (_, operation) => { operation(); return true; }, () => throw new InvalidOperationException());

        Assert.Equal(expected, result.Failure);
    }

    [Theory]
    [InlineData(FailureKind.DependencyUnavailable)]
    [InlineData(FailureKind.ServerUnreachable)]
    public void Call_ConfirmedOutage_SuppressesOperation(FailureKind outage)
    {
        ManualClock clock = new();
        ActiveServerConnection active = Connect(clock, new Probe());
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        lease.ObserveFailure(outage, isDuplex: false);
        ServiceCaller caller = new(active);

        ClientResult<bool> result = caller.Call<IAuthService, Action, bool>(ServiceEndpoints.AuthServicePath,
            (_, operation) => { operation(); return true; }, () => throw new InvalidOperationException());

        Assert.True(result.IsRequestSuppressed);
    }

    [Theory]
    [InlineData(false, FailureKind.DependencyUnavailable)]
    [InlineData(true, FailureKind.None)]
    public void EnsureAvailable_AfterDatabaseProbeDeadline_UsesDatabaseResult(bool isReady, FailureKind expected)
    {
        ManualClock clock = new();
        Probe probe = new() { IsDatabaseReady = isReady };
        ActiveServerConnection active = Connect(clock, probe);
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        lease.ObserveFailure(FailureKind.DependencyUnavailable, isDuplex: false);
        clock.Advance();

        Exception? failure = Record.Exception(() => lease.EnsureAvailable());

        Assert.Equal(expected, Classify(failure));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnsureAvailable_AfterDatabaseProbeDeadline_ChecksDatabaseOnce(bool isReady)
    {
        ManualClock clock = new();
        Probe probe = new() { IsDatabaseReady = isReady };
        ActiveServerConnection active = Connect(clock, probe);
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        lease.ObserveFailure(FailureKind.DependencyUnavailable, isDuplex: false);
        clock.Advance();

        Record.Exception(() => lease.EnsureAvailable());

        Assert.Equal(1, probe.DatabaseChecks);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void EnsureAvailable_AfterDatabaseProbeDeadline_SkipsTransportCheck(bool isReady)
    {
        ManualClock clock = new();
        Probe probe = new() { IsDatabaseReady = isReady };
        ActiveServerConnection active = Connect(clock, probe);
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        lease.ObserveFailure(FailureKind.DependencyUnavailable, isDuplex: false);
        clock.Advance();

        Record.Exception(() => lease.EnsureAvailable());

        Assert.Equal(0, probe.TransportChecks);
    }

    [Fact]
    public void EnsureAvailable_GuestAccessDuringSqlOutage_StaysAvailable()
    {
        ManualClock clock = new();
        ActiveServerConnection active = Connect(clock, new Probe());
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        lease.ObserveFailure(FailureKind.DependencyUnavailable, isDuplex: false);

        Exception? failure = Record.Exception(() => lease.EnsureAvailable(requiresDatabase: false));

        Assert.Null(failure);
    }

    [Fact]
    public void EnsureAvailable_DuplexFailure_DoesNotBlockIndependentRequests()
    {
        ManualClock clock = new();
        ActiveServerConnection active = Connect(clock, new Probe());
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        lease.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: true);

        Exception? failure = Record.Exception(() => lease.EnsureAvailable());

        Assert.Null(failure);
    }

    [Fact]
    public void EnsureAvailable_TransportProbeRecovers_AllowsRequest()
    {
        ManualClock clock = new();
        Probe probe = new();
        ActiveServerConnection active = Connect(clock, probe);
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        lease.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: false);
        clock.Advance();

        Exception? failure = Record.Exception(() => lease.EnsureAvailable());

        Assert.Equal(FailureKind.None, Classify(failure));
    }

    [Fact]
    public void EnsureAvailable_TransportProbeRecovers_SkipsDatabaseCheck()
    {
        ManualClock clock = new();
        Probe probe = new();
        ActiveServerConnection active = Connect(clock, probe);
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        lease.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: false);
        clock.Advance();

        Record.Exception(() => lease.EnsureAvailable());

        Assert.Equal(0, probe.DatabaseChecks);
    }

    [Fact]
    public void EnsureAvailable_TransportProbeRecovers_ChecksTransportOnce()
    {
        ManualClock clock = new();
        Probe probe = new();
        ActiveServerConnection active = Connect(clock, probe);
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        lease.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: false);
        clock.Advance();

        Record.Exception(() => lease.EnsureAvailable());

        Assert.Equal(1, probe.TransportChecks);
    }

    [Fact]
    public async Task EnsureAvailable_ProbeAlreadyRunning_ReturnsAlreadyObservedOutage()
    {
        ManualClock clock = new();
        using ManualResetEventSlim entered = new();
        using ManualResetEventSlim release = new();
        Probe probe = new() { BeforeTransport = () => { entered.Set(); release.Wait(); } };
        ActiveServerConnection active = Connect(clock, probe);
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        using TransportOperation concurrent = active.Acquire();
        lease.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: false);
        clock.Advance();
        Task first = Task.Run(() => lease.EnsureAvailable());
        Exception? rejected;
        try
        {
            if (!entered.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The recovery probe did not start.");
            }

            rejected = Record.Exception(() => concurrent.EnsureAvailable());
        }
        finally
        {
            release.Set();
            await first;
        }

        Assert.Equal(FailureKind.ServerUnreachable, Classify(rejected));
    }

    [Fact]
    public async Task EnsureAvailable_ProbeAlreadyRunning_DoesNotStartAnotherProbe()
    {
        ManualClock clock = new();
        using ManualResetEventSlim entered = new();
        using ManualResetEventSlim release = new();
        Probe probe = new() { BeforeTransport = () => { entered.Set(); release.Wait(); } };
        ActiveServerConnection active = Connect(clock, probe);
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation lease = active.Acquire();
        using TransportOperation concurrent = active.Acquire();
        lease.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: false);
        clock.Advance();
        Task first = Task.Run(() => lease.EnsureAvailable());
        try
        {
            if (!entered.Wait(TimeSpan.FromSeconds(5)))
            {
                throw new TimeoutException("The recovery probe did not start.");
            }

            Record.Exception(() => concurrent.EnsureAvailable());
        }
        finally
        {
            release.Set();
            await first;
        }

        Assert.Equal(1, probe.TransportChecks);
    }

    [Fact]
    public void CheckTransport_RecoveryThenOldRequestFails_LeavesAvailable()
    {
        ManualClock clock = new();
        ActiveServerConnection active = Connect(clock, new Probe());
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation old = active.Acquire();
        old.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: false);
        active.CheckTransport(CancellationToken.None);

        old.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: false);

        Assert.Equal(FailureKind.None, active.TransportFailure);
    }

    [Fact]
    public void CheckTransport_OutageReportedDuringProbe_DiscardsOlderSuccess()
    {
        ManualClock clock = new();
        Action? reportFailure = null;
        ActiveServerConnection active = Connect(clock, new Probe { BeforeTransport = () => reportFailure?.Invoke() });
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation call = active.Acquire();
        reportFailure = () => call.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: false);

        active.CheckTransport(CancellationToken.None);

        Assert.Equal(FailureKind.ServerUnreachable, active.TransportFailure);
    }

    [Fact]
    public void CheckTransport_ConcurrentChecks_StartOnlyOneProbe()
    {
        ManualClock clock = new();
        Action? requestSecondProbe = null;
        Probe probe = new() { BeforeTransport = () => requestSecondProbe?.Invoke() };
        ActiveServerConnection active = Connect(clock, probe);
        requestSecondProbe = () => active.CheckTransport(CancellationToken.None);

        active.CheckTransport(CancellationToken.None);

        Assert.Equal(1, probe.TransportChecks);
    }

    [Fact]
    public void ObserveFailure_ConcurrentRequestsFail_NotifiesTransportOutageOnce()
    {
        ActiveServerConnection active = Connect(new ManualClock(), new Probe());
        using TransportOperation access = TestValue.Require(active.TryReserveAccess());
        using TransportOperation first = active.Acquire();
        using TransportOperation second = active.Acquire();
        int notifications = 0;
        active.TransportOutageObserved += (_, _) => Interlocked.Increment(ref notifications);

        Parallel.Invoke(
            () => first.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: false),
            () => second.ObserveFailure(FailureKind.ServerUnreachable, isDuplex: false));

        Assert.Equal(1, notifications);
    }

    private static FailureKind Classify(Exception? failure)
    {
        return failure is null ? FailureKind.None : CommunicationFailureClassifier.Classify(failure);
    }

    private static ActiveServerConnection Connect(ManualClock clock, Probe probe)
    {
        ActiveServerConnection active = new(new PlayerSession(clock), clock, probe);
        using ServerConnectionChange change = TestValue.Require(active.TryBeginChange());
        change.Activate(new ClientNetTcpTransport(IPAddress.Loopback.ToString(), ServiceEndpoints.TcpPort));
        return active;
    }

    private sealed class ManualClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UnixEpoch;

        public override DateTimeOffset GetUtcNow()
        {
            return _now;
        }

        internal void Advance()
        {
            _now = _now.AddSeconds(5);
        }
    }

    private sealed class Probe : IServerAvailabilityProbe
    {
        internal int DatabaseChecks { get; private set; }
        internal int TransportChecks { get; private set; }
        internal bool IsDatabaseReady { get; init; }
        internal Action? BeforeTransport { get; init; }

        public ClientResult<bool> Check(IClientNetTcpTransport candidate, CancellationToken cancellation = default)
        {
            TransportChecks++;
            BeforeTransport?.Invoke();
            return ClientResult<bool>.Success(true);
        }

        public ClientResult<bool> CheckDatabase(IClientNetTcpTransport candidate)
        {
            DatabaseChecks++;
            return ClientResult<bool>.Success(IsDatabaseReady);
        }
    }
}

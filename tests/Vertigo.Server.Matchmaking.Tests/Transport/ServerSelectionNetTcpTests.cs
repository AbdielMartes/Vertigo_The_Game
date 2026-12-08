using Vertigo.Testing;
using System.Net;
using System.Net.Sockets;
using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Sessions;
using Vertigo.Client.Networking.Sessions.Services;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Security.Interfaces;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.Matchmaking.Tests.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

public sealed class ServerSelectionNetTcpTests
{
    [Fact]
    public async Task Switch_TwoTlsHosts_ReturnsReservation()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            Assert.NotNull(reservation);
        }
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_LeavesUnsetTryBeginChange()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            Assert.Null(selected.TryBeginChange());
        }
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_LeavesUnsetSelectedTryBeginChange()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);

        Assert.Null(selected.TryBeginChange());
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_ConfirmsLogout()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);
        _ = selected.TryBeginChange();

        Assert.True(access.Logout().Value);
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_HasOneGetPublicLobbies()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);
        _ = selected.TryBeginChange();
        _ = access.Logout().Value;
        Activate(selected, second.Transport, cleaner);

        UserSession secondUser = GetGuest(access);
        string secondRoom = second.Channel.CreateLobby(true, 3, second.RegisterPlayer().Token);
        lobby.JoinLobby(secondRoom, secondUser.Token);
        _ = lobby.GetPublicLobbiesPage(new(), secondUser.Token);

        Assert.Single(first.Channel.GetPublicLobbies(), room => room.LobbyCode == firstRoom);
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_MatchesLobbyCode()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);
        _ = selected.TryBeginChange();
        _ = access.Logout().Value;
        Activate(selected, second.Transport, cleaner);

        UserSession secondUser = GetGuest(access);
        string secondRoom = second.Channel.CreateLobby(true, 3, second.RegisterPlayer().Token);
        lobby.JoinLobby(secondRoom, secondUser.Token);
        DirectoryPage<LobbySummary, PublicLobbiesCursor> visible = lobby.GetPublicLobbiesPage(new(), secondUser.Token);
        _ = first.Channel.GetPublicLobbies();
        await VerifyPlayerJoinedAsync(lobby, second, secondRoom);
        _ = new StatisticsClient(caller).GetRanking(firstUser.Token);

        Assert.Equal(secondRoom, visible.Items.First().LobbyCode);
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_HasOneItems()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);
        _ = selected.TryBeginChange();
        _ = access.Logout().Value;
        Activate(selected, second.Transport, cleaner);

        UserSession secondUser = GetGuest(access);
        string secondRoom = second.Channel.CreateLobby(true, 3, second.RegisterPlayer().Token);
        lobby.JoinLobby(secondRoom, secondUser.Token);
        DirectoryPage<LobbySummary, PublicLobbiesCursor> visible = lobby.GetPublicLobbiesPage(new(), secondUser.Token);
        _ = first.Channel.GetPublicLobbies();
        await VerifyPlayerJoinedAsync(lobby, second, secondRoom);
        _ = new StatisticsClient(caller).GetRanking(firstUser.Token);

        Assert.Single(visible.Items);
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_ExcludesItems()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);
        _ = selected.TryBeginChange();
        _ = access.Logout().Value;
        Activate(selected, second.Transport, cleaner);

        UserSession secondUser = GetGuest(access);
        string secondRoom = second.Channel.CreateLobby(true, 3, second.RegisterPlayer().Token);
        lobby.JoinLobby(secondRoom, secondUser.Token);
        DirectoryPage<LobbySummary, PublicLobbiesCursor> visible = lobby.GetPublicLobbiesPage(new(), secondUser.Token);
        _ = first.Channel.GetPublicLobbies();
        await VerifyPlayerJoinedAsync(lobby, second, secondRoom);
        _ = new StatisticsClient(caller).GetRanking(firstUser.Token);

        Assert.DoesNotContain(visible.Items, room => room.LobbyCode == firstRoom);
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_MatchesErrorCode()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);
        _ = selected.TryBeginChange();
        _ = access.Logout().Value;
        Activate(selected, second.Transport, cleaner);

        UserSession secondUser = GetGuest(access);
        string secondRoom = second.Channel.CreateLobby(true, 3, second.RegisterPlayer().Token);
        lobby.JoinLobby(secondRoom, secondUser.Token);
        _ = lobby.GetPublicLobbiesPage(new(), secondUser.Token);
        _ = first.Channel.GetPublicLobbies();
        await VerifyPlayerJoinedAsync(lobby, second, secondRoom);
        ClientResult<List<RankingEntry>> delayed = new StatisticsClient(caller).GetRanking(firstUser.Token);

        Assert.Equal(ServiceErrorCodes.Unauthorized, delayed.ErrorCode);
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_LeavesEmptyMessages()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);
        _ = selected.TryBeginChange();
        _ = access.Logout().Value;
        Activate(selected, second.Transport, cleaner);

        UserSession secondUser = GetGuest(access);
        string secondRoom = second.Channel.CreateLobby(true, 3, second.RegisterPlayer().Token);
        lobby.JoinLobby(secondRoom, secondUser.Token);
        _ = lobby.GetPublicLobbiesPage(new(), secondUser.Token);
        _ = first.Channel.GetPublicLobbies();
        await VerifyPlayerJoinedAsync(lobby, second, secondRoom);
        _ = new StatisticsClient(caller).GetRanking(firstUser.Token);

        Assert.Empty(second.Log.Messages(2003));
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_ConfirmsAccessLogout()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);
        _ = selected.TryBeginChange();
        _ = access.Logout().Value;
        Activate(selected, second.Transport, cleaner);

        UserSession secondUser = GetGuest(access);
        string secondRoom = second.Channel.CreateLobby(true, 3, second.RegisterPlayer().Token);
        lobby.JoinLobby(secondRoom, secondUser.Token);
        _ = lobby.GetPublicLobbiesPage(new(), secondUser.Token);
        _ = first.Channel.GetPublicLobbies();
        await VerifyPlayerJoinedAsync(lobby, second, secondRoom);
        _ = new StatisticsClient(caller).GetRanking(firstUser.Token);
        _ = second.Log.Messages(2003);

        Assert.True(access.Logout().Value);
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_MatchesFailure()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);
        _ = selected.TryBeginChange();
        _ = access.Logout().Value;
        Activate(selected, second.Transport, cleaner);

        UserSession secondUser = GetGuest(access);
        string secondRoom = second.Channel.CreateLobby(true, 3, second.RegisterPlayer().Token);
        lobby.JoinLobby(secondRoom, secondUser.Token);
        _ = lobby.GetPublicLobbiesPage(new(), secondUser.Token);
        _ = first.Channel.GetPublicLobbies();
        await VerifyPlayerJoinedAsync(lobby, second, secondRoom);
        _ = new StatisticsClient(caller).GetRanking(firstUser.Token);
        _ = second.Log.Messages(2003);
        _ = access.Logout().Value;

        Assert.Equal(FailureKind.ConfigurationFailure, access.ResumeSession(firstUser.Token).Failure);
    }

    [Fact]
    public async Task Switch_TwoTlsHosts_LeavesEmptyLogMessages()
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);

        Activate(selected, first.Transport, cleaner);
        using (TransportOperation? reservation = selected.TryReserveAccess())
        {
            _ = selected.TryBeginChange();
        }

        UserSession firstUser = GetGuest(access);
        string firstRoom = first.Channel.CreateLobby(true, 3, first.RegisterPlayer().Token);
        lobby.JoinLobby(firstRoom, firstUser.Token);
        await VerifyPlayerJoinedAsync(lobby, first, firstRoom);
        _ = selected.TryBeginChange();
        _ = access.Logout().Value;
        Activate(selected, second.Transport, cleaner);

        UserSession secondUser = GetGuest(access);
        string secondRoom = second.Channel.CreateLobby(true, 3, second.RegisterPlayer().Token);
        lobby.JoinLobby(secondRoom, secondUser.Token);
        _ = lobby.GetPublicLobbiesPage(new(), secondUser.Token);
        _ = first.Channel.GetPublicLobbies();
        await VerifyPlayerJoinedAsync(lobby, second, secondRoom);
        _ = new StatisticsClient(caller).GetRanking(firstUser.Token);
        _ = second.Log.Messages(2003);
        _ = access.Logout().Value;

        _ = access.ResumeSession(firstUser.Token).Failure;

        Assert.Empty(second.Log.Messages(2003));
    }

    [Theory]
    [InlineData(TestCertificates.WrongName, FailureKind.ServerIdentityFailure)]
    [InlineData(TestCertificates.Expired, FailureKind.CertificateFailure)]
    public async Task Check_CertificateRejected_MatchesFailure(string certificate, FailureKind expected)
    {
        await using LobbyHarness host = await LobbyHarness.StartWithCertificateAsync(certificate);

        ClientResult<bool> result = new ServerAvailabilityProbe().Check(host.Transport);

        Assert.Equal(expected, result.Failure);
    }

    [Theory]
    [InlineData(TestCertificates.WrongName)]
    [InlineData(TestCertificates.Expired)]
    public async Task Check_CertificateRejected_RejectsIsSuccess(string certificate)
    {
        await using LobbyHarness host = await LobbyHarness.StartWithCertificateAsync(certificate);

        ClientResult<bool> result = new ServerAvailabilityProbe().Check(host.Transport);

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task Check_UntrustedAuthority_RejectsTls()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        using TestCertificates unrelated = new();
        ClientNetTcpTransport candidate = new(host.Address.Uri.Host, host.Address.Uri.Port, unrelated.RootPath);

        ClientResult<bool> result = new ServerAvailabilityProbe().Check(candidate);

        Assert.Equal(FailureKind.CertificateFailure, result.Failure);
    }

    [Fact]
    public async Task Check_ValidTls_ConfirmsIsSuccess()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        using IServiceScope scope = host.Services.CreateScope();
        VertigoDatabaseContext db = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        _ = db.SessionTokens.Count();

        ClientResult<bool> result = new ServerAvailabilityProbe().Check(host.Transport);

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Check_ValidTls_ConfirmsResult()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        using IServiceScope scope = host.Services.CreateScope();
        VertigoDatabaseContext db = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        _ = db.SessionTokens.Count();

        ClientResult<bool> result = new ServerAvailabilityProbe().Check(host.Transport);

        Assert.True(result.Value);
    }

    [Fact]
    public async Task Check_ValidTls_MatchesSessionTokens()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        using IServiceScope scope = host.Services.CreateScope();
        VertigoDatabaseContext db = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        int before = db.SessionTokens.Count();

        _ = new ServerAvailabilityProbe().Check(host.Transport);

        Assert.Equal(before, db.SessionTokens.Count());
    }

    [Fact]
    public async Task Check_ValidTls_LeavesEmptyMessages()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        using IServiceScope scope = host.Services.CreateScope();
        VertigoDatabaseContext db = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        _ = db.SessionTokens.Count();

        _ = new ServerAvailabilityProbe().Check(host.Transport);

        Assert.Empty(host.Log.Messages(2001));
    }

    [Fact]
    public async Task Check_ValidTls_LeavesEmptyLogMessages()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        using IServiceScope scope = host.Services.CreateScope();
        VertigoDatabaseContext db = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        _ = db.SessionTokens.Count();

        _ = new ServerAvailabilityProbe().Check(host.Transport);
        _ = host.Log.Messages(2001);

        Assert.Empty(host.Log.Messages(2002));
    }

    [Theory]
    [InlineData(true, FailureKind.Timeout)]
    [InlineData(false, FailureKind.ServerUnreachable)]
    public void Check_EndpointDoesNotAnswer_ClassifiesNetworkFailure(bool listen, FailureKind expected)
    {
        using TestCertificates material = new();
        using TcpListener endpoint = new(IPAddress.Loopback, 0);
        endpoint.Start();
        int port = ((IPEndPoint)endpoint.LocalEndpoint).Port;
        if (!listen)
        {
            endpoint.Stop();
        }

        ClientNetTcpTransport candidate = new("127.0.0.1", port, material.RootPath);
        ClientResult<bool> result = new ServerAvailabilityProbe().Check(candidate);

        Assert.Equal(expected, result.Failure);
    }

    [Fact]
    public async Task Check_CanceledDuringNetTcpHandshake_MatchesReadAsync()
    {
        using TestCertificates material = new();
        using TcpListener endpoint = new(IPAddress.Loopback, 0);
        endpoint.Start();
        int port = ((IPEndPoint)endpoint.LocalEndpoint).Port;
        ClientNetTcpTransport candidate = new("127.0.0.1", port, material.RootPath);
        using CancellationTokenSource cancellation = new();
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(8));
        _ = Task.Run(() => new ServerAvailabilityProbe().Check(
            candidate, cancellation.Token));
        using TcpClient reachability = await endpoint.AcceptTcpClientAsync(deadline.Token);
        using NetworkStream reachabilityStream = reachability.GetStream();

        Assert.Equal(0, await reachabilityStream.ReadAsync(new byte[1], deadline.Token));
    }

    [Fact]
    public async Task Check_CanceledDuringNetTcpHandshake_ThrowsOperationCanceledException()
    {
        using TestCertificates material = new();
        using TcpListener endpoint = new(IPAddress.Loopback, 0);
        endpoint.Start();
        int port = ((IPEndPoint)endpoint.LocalEndpoint).Port;
        ClientNetTcpTransport candidate = new("127.0.0.1", port, material.RootPath);
        using CancellationTokenSource cancellation = new();
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(8));
        Task<ClientResult<bool>> pending = Task.Run(() => new ServerAvailabilityProbe().Check(
            candidate, cancellation.Token));
        using TcpClient reachability = await endpoint.AcceptTcpClientAsync(deadline.Token);
        using NetworkStream reachabilityStream = reachability.GetStream();
        _ = await reachabilityStream.ReadAsync(new byte[1], deadline.Token);
        using TcpClient connection = await endpoint.AcceptTcpClientAsync(deadline.Token);

        await cancellation.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending.WaitAsync(deadline.Token));
    }

    [Fact]
    public async Task Check_CanceledDuringNetTcpHandshake_ConfirmsIsCompleted()
    {
        using TestCertificates material = new();
        using TcpListener endpoint = new(IPAddress.Loopback, 0);
        endpoint.Start();
        int port = ((IPEndPoint)endpoint.LocalEndpoint).Port;
        ClientNetTcpTransport candidate = new("127.0.0.1", port, material.RootPath);
        using CancellationTokenSource cancellation = new();
        using CancellationTokenSource deadline = new(TimeSpan.FromSeconds(8));
        Task<ClientResult<bool>> pending = Task.Run(() => new ServerAvailabilityProbe().Check(
            candidate, cancellation.Token));
        using TcpClient reachability = await endpoint.AcceptTcpClientAsync(deadline.Token);
        using NetworkStream reachabilityStream = reachability.GetStream();
        _ = await reachabilityStream.ReadAsync(new byte[1], deadline.Token);
        using TcpClient connection = await endpoint.AcceptTcpClientAsync(deadline.Token);

        await cancellation.CancelAsync();
        await Record.ExceptionAsync(() => pending.WaitAsync(deadline.Token));

        Assert.True(pending.IsCompleted);
    }

    [Fact]
    public async Task Check_TrustedEndpointWithoutAvailabilityOperation_RejectsIsSuccess()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();

        ClientResult<bool> result = new ServerAvailabilityProbe().Check(new OtherService(host.Transport));

        Assert.False(result.IsSuccess);
    }

    [Fact]
    public async Task Check_TrustedEndpointWithoutAvailabilityOperation_ChangesFailure()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();

        ClientResult<bool> result = new ServerAvailabilityProbe().Check(new OtherService(host.Transport));

        Assert.NotEqual(FailureKind.CertificateFailure, result.Failure);
    }

    [Fact]
    public async Task Check_TrustedEndpointWithoutAvailabilityOperation_ChangesResultFailure()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();

        ClientResult<bool> result = new ServerAvailabilityProbe().Check(new OtherService(host.Transport));

        Assert.NotEqual(FailureKind.ServerUnreachable, result.Failure);
    }

    [Fact]
    public async Task Check_TrustedEndpointWithoutAvailabilityOperation_ConfirmsCheck()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();

        _ = new ServerAvailabilityProbe().Check(new OtherService(host.Transport));

        Assert.True(new ServerAvailabilityProbe().Check(host.Transport).Value);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Check_LocalAuthorityUnavailable_ReturnsCertificateFailure(bool corrupt)
    {
        using TestCertificates material = new();
        if (corrupt)
        {
            File.WriteAllText(material.RootPath, "invalid test certificate");
        }
        else
        {
            File.Delete(material.RootPath);
        }

        ClientNetTcpTransport transport = new("127.0.0.1", 8081, material.RootPath);

        Assert.Equal(FailureKind.CertificateFailure, new ServerAvailabilityProbe().Check(transport).Failure);
    }

    private sealed class OtherService(IClientNetTcpTransport transport) : IClientNetTcpTransport
    {
        public NetTcpBinding CreateBinding()
        {
            return transport.CreateBinding();
        }

        public EndpointAddress CreateEndpoint(string servicePath)
        {
            return transport.CreateEndpoint(ServiceEndpoints.StatisticsServicePath);
        }

        public void ConfigureFactory(ChannelFactory factory)
        {
            transport.ConfigureFactory(factory);
        }

        public void ValidateTrustConfiguration()
        {
            transport.ValidateTrustConfiguration();
        }
    }

    private static async Task VerifyPlayerJoinedAsync(LobbyClient lobby, LobbyHarness host, string room)
    {
        TaskCompletionSource<Guid> received = new(TaskCreationOptions.RunContinuationsAsynchronously);
        lobby.PlayerJoined += HandleLobbyPlayerJoined;
        try
        {
            var guest = host.Guests.Create();
            host.Channel.JoinLobby(room, guest.Token);

            if (guest.PlayerId != await received.Task.WaitAsync(TimeSpan.FromSeconds(5)))
            {
                throw new InvalidOperationException("The fixture did not receive its expected lobby callback.");
            }
        }
        finally
        {
            lobby.PlayerJoined -= HandleLobbyPlayerJoined;
        }

        void HandleLobbyPlayerJoined(object? sender, LobbyMember player)
        {
            received.TrySetResult(player.PlayerId);
        }
    }

    private static void Activate(ActiveServerConnection selected, ClientNetTcpTransport candidate,
        SessionTransportCleaner cleaner)
    {
        using ServerConnectionChange change = TestValue.Require(selected.TryBeginChange());
        if (!new ServerAvailabilityProbe().Check(candidate).Value)
        {
            throw new InvalidOperationException("The laboratory transport probe did not validate the fixture.");
        }

        cleaner.DisconnectAll();
        change.Activate(candidate);
    }

    private static UserSession GetGuest(SessionCoordinator access)
    {
        ClientResult<UserSession> result = access.CreateGuestSession();
        if (!result.IsSuccess)
        {
            throw new InvalidOperationException("The laboratory guest session could not be created.");
        }

        return TestValue.Require(result.Value);
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task Connect_AfterSelection_BindsGuestToChosenHost(bool afterSwitch, bool chosen)
    {
        await using LobbyHarness first = await LobbyHarness.StartAsync();
        await using LobbyHarness second = await LobbyHarness.StartAsync();
        PlayerSession session = new(TimeProvider.System);
        ActiveServerConnection selected = new(session);
        using LobbyClient lobby = new(selected);
        using FriendshipNotificationClient notifications = new(selected);
        SessionTransportCleaner cleaner = new(lobby, notifications);
        ServiceCaller caller = new(selected);
        SessionCoordinator access = new(new AuthClient(caller), session, selected);
        Activate(selected, first.Transport, cleaner);
        UserSession user = GetGuest(access);
        if (afterSwitch)
        {
            access.Logout();
            Activate(selected, second.Transport, cleaner);
            user = GetGuest(access);
        }

        LobbyHarness owner = afterSwitch == chosen ? second : first;
        ITokenGenerator tokens = owner.Services.GetRequiredService<ITokenGenerator>();
        string hash = tokens.HashSessionToken(user.Token);
        bool stored = owner.Guests.Find(hash)?.PlayerId == user.PlayerId;

        Assert.Equal(chosen, stored);
    }
}

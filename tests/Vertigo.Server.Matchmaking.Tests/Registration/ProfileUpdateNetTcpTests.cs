using System.ServiceModel;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.Matchmaking.Tests.Transport;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Registration;

public sealed class ProfileUpdateNetTcpTests
{
    [Fact]
    public async Task UpdateProfile_RegisteredPlayer_PropagatesChangesToSessionLobbyAndMatch()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string guest = server.Guests.Create().Token;
        using ChannelFactory<IAccountService> accounts = OpenFactory<IAccountService>(server, "/AccountService");
        using ChannelFactory<IAuthService> auth = OpenFactory<IAuthService>(server, "/AuthService");
        using ChannelFactory<IStatisticsService> stats = OpenFactory<IStatisticsService>(server, "/StatisticsService");
        IAccountService account = accounts.CreateChannel();
        IAuthService authentication = auth.CreateChannel();
        IStatisticsService statistics = stats.CreateChannel();

        try
        {
            ProfileUpdate edit = new() { Username = " TorreNueva ", AvatarId = 6, CountryCode = " mx " };
            Assert.True(account.UpdateProfile(edit, token));

            UserSession session = authentication.ResumeSession(token);
            Assert.Equal(("TorreNueva", 6), (session.Username, session.AvatarId));
            Assert.Equal("MX", statistics.GetMyRecord(token).CountryCode);
            VerifyLobbyAndMatch(server.Channel, (token, session.PlayerId), guest);
        }
        finally
        {
            ((IClientChannel)account).Abort();
            ((IClientChannel)authentication).Abort();
            ((IClientChannel)statistics).Abort();
            accounts.Abort();
            auth.Abort();
            stats.Abort();
        }
    }

    [Fact]
    public async Task UpdateProfile_RejectsInvalidFieldsDuplicateNameAndGuest_AndCanClearCountry()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string other = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string guest = server.Guests.Create().Token;
        using ChannelFactory<IAccountService> accounts = OpenFactory<IAccountService>(server, "/AccountService");
        using ChannelFactory<IStatisticsService> stats = OpenFactory<IStatisticsService>(server, "/StatisticsService");
        IAccountService account = accounts.CreateChannel();
        IStatisticsService statistics = stats.CreateChannel();

        try
        {
            Assert.True(account.UpdateProfile(new ProfileUpdate { Username = "OtraTorre" }, other));
            ProfileUpdate valid = new() { Username = "MiTorre", AvatarId = 2, CountryCode = "CL" };
            Assert.True(account.UpdateProfile(valid, token));
            VerifyFault(account, (token, null), ServiceErrorCodes.InvalidData);
            VerifyFault(account, (token, new ProfileUpdate { Username = "xx" }), ServiceErrorCodes.InvalidData);
            VerifyFault(account, (token, new ProfileUpdate { Username = "MiTorre", AvatarId = 999 }),
                ServiceErrorCodes.InvalidData);
            VerifyFault(account, (token, new ProfileUpdate { Username = "MiTorre", CountryCode = "ZZ" }),
                ServiceErrorCodes.InvalidData);
            VerifyFault(account, (token, new ProfileUpdate { Username = "OtraTorre", CountryCode = "AR" }),
                ServiceErrorCodes.UsernameAlreadyRegistered);
            VerifyFault(account, (guest, valid), ServiceErrorCodes.Unauthorized);
            PlayerMatchRecord before = statistics.GetMyRecord(token);
            Assert.Equal(("CL", 2), (before.CountryCode, before.AvatarId));

            valid.CountryCode = " za ";
            Assert.True(account.UpdateProfile(valid, token));
            Assert.Equal("ZA", statistics.GetMyRecord(token).CountryCode);

            valid.CountryCode = null;
            Assert.True(account.UpdateProfile(valid, token));
            Assert.Null(statistics.GetMyRecord(token).CountryCode);
        }
        finally
        {
            ((IClientChannel)account).Abort();
            ((IClientChannel)statistics).Abort();
            accounts.Abort();
            stats.Abort();
        }
    }

    [SqlServerFact]
    public async Task UpdateProfile_SimultaneousCaseVariants_OnlyOnePlayerClaimsTheName()
    {
        using MigrationDatabase database = new();
        database.Prepare();
        PagingCommandRecorder recorder = new();
        await using LobbyHarness server = await LobbyHarness.StartDirectoryAsync(recorder, database.RuntimeConnection);
        DateTime expiration = DateTime.UtcNow.AddMinutes(5);
        string firstToken = server.SeedRegisteredSession(expiration, false);
        string secondToken = server.SeedRegisteredSession(expiration, false);
        using Barrier barrier = new(2);

        Task<string?> first = Task.Run(() => TryRename(server, barrier, ("SameTower", firstToken)));
        Task<string?> second = Task.Run(() => TryRename(server, barrier, ("sametower", secondToken)));
        string?[] results = await Task.WhenAll(first, second);

        Assert.Single(results, result => result is null);
        Assert.Contains(ServiceErrorCodes.UsernameAlreadyRegistered, results);
    }

    private static string? TryRename(LobbyHarness server, Barrier barrier, (string Username, string Token) edit)
    {
        using ChannelFactory<IAccountService> factory = OpenFactory<IAccountService>(server, "/AccountService");
        IAccountService account = factory.CreateChannel();
        string? faultCode = null;
        try
        {
            Assert.True(barrier.SignalAndWait(TimeSpan.FromSeconds(10)));
            Assert.True(account.UpdateProfile(new ProfileUpdate { Username = edit.Username }, edit.Token));
        }
        catch (FaultException<ServiceFault> ex)
        {
            faultCode = ex.Detail.ErrorCode;
        }
        finally
        {
            ((IClientChannel)account).Abort();
            factory.Abort();
        }

        return faultCode;
    }

    private static ChannelFactory<T> OpenFactory<T>(LobbyHarness server, string path) where T : class
    {
        return server.CreateFactory<T>(path);
    }

    private static void VerifyFault(IAccountService account, (string Token, ProfileUpdate? Edit) request,
        string errorCode)
    {
        FaultException<ServiceFault> fault = Assert.Throws<FaultException<ServiceFault>>(
            () => account.UpdateProfile(request.Edit!, request.Token));
        Assert.Equal(errorCode, fault.Detail.ErrorCode);
    }

    private static void VerifyLobbyAndMatch(ILobbyService lobby, (string Token, Guid PlayerId) host, string guest)
    {
        string code = lobby.CreateLobby(true, 2, host.Token);
        LobbyAdmission admission = lobby.JoinLobby(code, guest);
        LobbyMember member = Assert.Single(admission.ExistingMembers);
        Assert.Equal(("TorreNueva", 6), (member.Username, member.AvatarId));
        lobby.SetReady(code, true, host.Token);
        lobby.SetReady(code, true, guest);
        lobby.StartMatch(code, host.Token);

        MatchObservation board = lobby.ReadBoard(code, guest);
        MatchBoardPlayer player = Assert.Single(board.Players, candidate => candidate.PlayerId == host.PlayerId);
        Assert.Equal(("TorreNueva", 6), (player.Username, player.AvatarId));
        Assert.Null(Assert.Single(board.Players, candidate => candidate.PlayerId != host.PlayerId).AvatarId);
    }
}

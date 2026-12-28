using System.ServiceModel;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.Matchmaking.Tests.Transport;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Registration;

public sealed partial class ProfileUpdateNetTcpTests
{
    [Fact]
    public async Task UpdateProfile_RegisteredPlayer_ConfirmsUpdateProfile()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        _ = server.Guests.Create().Token;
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
    public async Task UpdateProfile_RegisteredPlayer_MatchesUsername()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        _ = server.Guests.Create().Token;
        using ChannelFactory<IAccountService> accounts = OpenFactory<IAccountService>(server, "/AccountService");
        using ChannelFactory<IAuthService> auth = OpenFactory<IAuthService>(server, "/AuthService");
        using ChannelFactory<IStatisticsService> stats = OpenFactory<IStatisticsService>(server, "/StatisticsService");
        IAccountService account = accounts.CreateChannel();
        IAuthService authentication = auth.CreateChannel();
        IStatisticsService statistics = stats.CreateChannel();

        try
        {
            ProfileUpdate edit = new() { Username = " TorreNueva ", AvatarId = 6, CountryCode = " mx " };
            _ = account.UpdateProfile(edit, token);

            UserSession session = authentication.ResumeSession(token);

            Assert.Equal("TorreNueva", session.Username);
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
    public async Task UpdateProfile_RegisteredPlayer_MatchesAvatarId()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        _ = server.Guests.Create().Token;
        using ChannelFactory<IAccountService> accounts = OpenFactory<IAccountService>(server, "/AccountService");
        using ChannelFactory<IAuthService> auth = OpenFactory<IAuthService>(server, "/AuthService");
        using ChannelFactory<IStatisticsService> stats = OpenFactory<IStatisticsService>(server, "/StatisticsService");
        IAccountService account = accounts.CreateChannel();
        IAuthService authentication = auth.CreateChannel();
        IStatisticsService statistics = stats.CreateChannel();

        try
        {
            ProfileUpdate edit = new() { Username = " TorreNueva ", AvatarId = 6, CountryCode = " mx " };
            _ = account.UpdateProfile(edit, token);

            UserSession session = authentication.ResumeSession(token);

            Assert.Equal(6, session.AvatarId);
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
    public async Task UpdateProfile_RegisteredPlayer_MatchesCountryCode()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        _ = server.Guests.Create().Token;
        using ChannelFactory<IAccountService> accounts = OpenFactory<IAccountService>(server, "/AccountService");
        using ChannelFactory<IAuthService> auth = OpenFactory<IAuthService>(server, "/AuthService");
        using ChannelFactory<IStatisticsService> stats = OpenFactory<IStatisticsService>(server, "/StatisticsService");
        IAccountService account = accounts.CreateChannel();
        IAuthService authentication = auth.CreateChannel();
        IStatisticsService statistics = stats.CreateChannel();

        try
        {
            ProfileUpdate edit = new() { Username = " TorreNueva ", AvatarId = 6, CountryCode = " mx " };
            _ = account.UpdateProfile(edit, token);

            _ = authentication.ResumeSession(token);

            Assert.Equal("MX", statistics.GetMyRecord(token).CountryCode);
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
    public async Task UpdateProfile_RejectsInvalidFieldsDuplicateNameAndGuest_ConfirmsUpdateProfile()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        _ = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string other = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        _ = server.Guests.Create().Token;
        using ChannelFactory<IAccountService> accounts = OpenFactory<IAccountService>(server, "/AccountService");
        using ChannelFactory<IStatisticsService> stats = OpenFactory<IStatisticsService>(server, "/StatisticsService");
        IAccountService account = accounts.CreateChannel();
        IStatisticsService statistics = stats.CreateChannel();

        try
        {
            Assert.True(account.UpdateProfile(new ProfileUpdate { Username = "OtraTorre" }, other));
        }
        finally
        {
            ((IClientChannel)account).Abort();
            ((IClientChannel)statistics).Abort();
            accounts.Abort();
            stats.Abort();
        }
    }

    [Fact]
    public async Task UpdateProfile_RejectsInvalidFieldsDuplicateNameAndGuest_ConfirmsAccountUpdateProfile()
    {
        await using LobbyHarness server = await LobbyHarness.StartAsync();
        string token = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        string other = server.SeedRegisteredSession(DateTime.UtcNow.AddMinutes(5), false);
        _ = server.Guests.Create().Token;
        using ChannelFactory<IAccountService> accounts = OpenFactory<IAccountService>(server, "/AccountService");
        using ChannelFactory<IStatisticsService> stats = OpenFactory<IStatisticsService>(server, "/StatisticsService");
        IAccountService account = accounts.CreateChannel();
        IStatisticsService statistics = stats.CreateChannel();

        try
        {
            _ = account.UpdateProfile(new ProfileUpdate { Username = "OtraTorre" }, other);
            ProfileUpdate valid = new() { Username = "MiTorre", AvatarId = 2, CountryCode = "CL" };

            Assert.True(account.UpdateProfile(valid, token));
        }
        finally
        {
            ((IClientChannel)account).Abort();
            ((IClientChannel)statistics).Abort();
            accounts.Abort();
            stats.Abort();
        }
    }

    [Fact]
    public async Task UpdateProfile_RejectsInvalidFieldsDuplicateNameAndGuest_MatchesCountryCode()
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
            _ = account.UpdateProfile(new ProfileUpdate { Username = "OtraTorre" }, other);
            ProfileUpdate valid = new() { Username = "MiTorre", AvatarId = 2, CountryCode = "CL" };
            _ = account.UpdateProfile(valid, token);
            _ = ReadRejectedProfileEdits(account, token, (guest, valid));
            PlayerMatchRecord before = statistics.GetMyRecord(token);

            Assert.Equal("CL", before.CountryCode);
        }
        finally
        {
            ((IClientChannel)account).Abort();
            ((IClientChannel)statistics).Abort();
            accounts.Abort();
            stats.Abort();
        }
    }

    [Fact]
    public async Task UpdateProfile_RejectsInvalidFieldsDuplicateNameAndGuest_MatchesAvatarId()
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
            _ = account.UpdateProfile(new ProfileUpdate { Username = "OtraTorre" }, other);
            ProfileUpdate valid = new() { Username = "MiTorre", AvatarId = 2, CountryCode = "CL" };
            _ = account.UpdateProfile(valid, token);
            _ = ReadRejectedProfileEdits(account, token, (guest, valid));
            PlayerMatchRecord before = statistics.GetMyRecord(token);

            Assert.Equal(2, before.AvatarId);
        }
        finally
        {
            ((IClientChannel)account).Abort();
            ((IClientChannel)statistics).Abort();
            accounts.Abort();
            stats.Abort();
        }
    }

    [Fact]
    public async Task UpdateProfile_RejectsInvalidFieldsDuplicateNameAndGuest_ConfirmsValidUpdateProfile()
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
            _ = account.UpdateProfile(new ProfileUpdate { Username = "OtraTorre" }, other);
            ProfileUpdate valid = new() { Username = "MiTorre", AvatarId = 2, CountryCode = "CL" };
            _ = account.UpdateProfile(valid, token);
            _ = ReadRejectedProfileEdits(account, token, (guest, valid));
            _ = statistics.GetMyRecord(token);

            valid.CountryCode = " za ";

            Assert.True(account.UpdateProfile(valid, token));
        }
        finally
        {
            ((IClientChannel)account).Abort();
            ((IClientChannel)statistics).Abort();
            accounts.Abort();
            stats.Abort();
        }
    }

    [Fact]
    public async Task UpdateProfile_RejectsInvalidFieldsDuplicateNameAndGuest_MatchesGetMyRecordCountryCode()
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
            _ = account.UpdateProfile(new ProfileUpdate { Username = "OtraTorre" }, other);
            ProfileUpdate valid = new() { Username = "MiTorre", AvatarId = 2, CountryCode = "CL" };
            _ = account.UpdateProfile(valid, token);
            _ = ReadRejectedProfileEdits(account, token, (guest, valid));
            _ = statistics.GetMyRecord(token);

            valid.CountryCode = " za ";
            _ = account.UpdateProfile(valid, token);

            Assert.Equal("ZA", statistics.GetMyRecord(token).CountryCode);
        }
        finally
        {
            ((IClientChannel)account).Abort();
            ((IClientChannel)statistics).Abort();
            accounts.Abort();
            stats.Abort();
        }
    }

    [Fact]
    public async Task UpdateProfile_RejectsInvalidFieldsDuplicateNameAndGuest_ConfirmsTokenUpdateProfile()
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
            _ = account.UpdateProfile(new ProfileUpdate { Username = "OtraTorre" }, other);
            ProfileUpdate valid = new() { Username = "MiTorre", AvatarId = 2, CountryCode = "CL" };
            _ = account.UpdateProfile(valid, token);
            _ = ReadRejectedProfileEdits(account, token, (guest, valid));
            _ = statistics.GetMyRecord(token);

            valid.CountryCode = " za ";
            _ = account.UpdateProfile(valid, token);
            _ = statistics.GetMyRecord(token).CountryCode;

            valid.CountryCode = null;

            Assert.True(account.UpdateProfile(valid, token));
        }
        finally
        {
            ((IClientChannel)account).Abort();
            ((IClientChannel)statistics).Abort();
            accounts.Abort();
            stats.Abort();
        }
    }

    [Fact]
    public async Task UpdateProfile_RejectsInvalidFieldsDuplicateNameAndGuest_LeavesUnsetCountryCode()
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
            _ = account.UpdateProfile(new ProfileUpdate { Username = "OtraTorre" }, other);
            ProfileUpdate valid = new() { Username = "MiTorre", AvatarId = 2, CountryCode = "CL" };
            _ = account.UpdateProfile(valid, token);
            _ = ReadRejectedProfileEdits(account, token, (guest, valid));
            _ = statistics.GetMyRecord(token);

            valid.CountryCode = " za ";
            _ = account.UpdateProfile(valid, token);
            _ = statistics.GetMyRecord(token).CountryCode;

            valid.CountryCode = null;
            _ = account.UpdateProfile(valid, token);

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
    public async Task UpdateProfile_SimultaneousCaseVariants_HasOneResults()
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
    }

    [SqlServerFact]
    public async Task UpdateProfile_SimultaneousCaseVariants_IncludesUsernameAlreadyRegistered()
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

        Assert.Contains(ServiceErrorCodes.UsernameAlreadyRegistered, results);
    }

    private static string? TryRename(LobbyHarness server, Barrier barrier, (string Username, string Token) edit)
    {
        using ChannelFactory<IAccountService> factory = OpenFactory<IAccountService>(server, "/AccountService");
        IAccountService account = factory.CreateChannel();
        string? faultCode = null;
        try
        {
            if (!barrier.SignalAndWait(TimeSpan.FromSeconds(10)))
            {
                throw new TimeoutException("The test did not reach its synchronization point.");
            }
            bool updated = account.UpdateProfile(new ProfileUpdate { Username = edit.Username }, edit.Token);
            if (!updated)
            {
                faultCode = "UpdateWasNotApplied";
            }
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

    [Fact]
    public async Task UpdateProfile_InvalidEdits_ReturnsExpectedFaultCodes()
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
            _ = account.UpdateProfile(new ProfileUpdate { Username = "OtraTorre" }, other);
            ProfileUpdate valid = new() { Username = "MiTorre", AvatarId = 2, CountryCode = "CL" };
            _ = account.UpdateProfile(valid, token);
            string?[] faults = ReadRejectedProfileEdits(account, token, (guest, valid));

            Assert.Equal(new[]
            {
                ServiceErrorCodes.InvalidData, ServiceErrorCodes.InvalidData, ServiceErrorCodes.InvalidData,
                ServiceErrorCodes.InvalidData, ServiceErrorCodes.UsernameAlreadyRegistered,
                ServiceErrorCodes.Unauthorized
            }, faults);
        }
        finally
        {
            ((IClientChannel)account).Abort();
            ((IClientChannel)statistics).Abort();
            accounts.Abort();
            stats.Abort();
        }
    }

    private static string?[] ReadRejectedProfileEdits(IAccountService account, string token,
        (string Guest, ProfileUpdate Valid) access)
    {
        return
        [
            ReadProfileFault(account, null, token),
            ReadProfileFault(account, new ProfileUpdate { Username = "xx" }, token),
            ReadProfileFault(account, new ProfileUpdate { Username = "MiTorre", AvatarId = 999 }, token),
            ReadProfileFault(account, new ProfileUpdate { Username = "MiTorre", CountryCode = "ZZ" }, token),
            ReadProfileFault(account, new ProfileUpdate { Username = "OtraTorre", CountryCode = "AR" }, token),
            ReadProfileFault(account, access.Valid, access.Guest)
        ];
    }

    private static string? ReadProfileFault(IAccountService account, ProfileUpdate? edit, string token)
    {
        return (Record.Exception(() => account.UpdateProfile(edit!, token))
            as FaultException<ServiceFault>)?.Detail.ErrorCode;
    }

}

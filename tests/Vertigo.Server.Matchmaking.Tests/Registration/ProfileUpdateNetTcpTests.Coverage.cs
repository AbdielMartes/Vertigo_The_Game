using Microsoft.EntityFrameworkCore;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.Matchmaking.Tests.Lobbies;
using Vertigo.Server.Matchmaking.Tests.Persistence;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.Matchmaking.Tests.Transport;

namespace Vertigo.Server.Matchmaking.Tests.Registration;

public sealed partial class ProfileUpdateNetTcpTests
{
    private const string ProfileOwner = "OriginalTower";
    private const string ProfilePeer = "ReservedTower";

    [SqlServerTheory]
    [InlineData("avatar")]
    [InlineData("country")]
    [InlineData("username")]
    public async Task UpdateProfile_OneFieldChanged_PersistsOnlySelectedField(string field)
    {
        (string Name, string Country, int? Avatar) expected = field switch
        {
            "avatar" => (ProfileOwner, "MX", 6),
            "country" => (ProfileOwner, "CL", 2),
            "username" => ("RenamedTower", "MX", 2),
            _ => throw new ArgumentOutOfRangeException(nameof(field))
        };
        using MigrationDatabase lab = new();
        lab.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            lab.RuntimeConnection);
        AuthenticatedSession owner = host.RegisterPlayer();
        AccountClient client = new(new ServiceCaller(host.Transport));
        _ = client.UpdateProfile(NewProfile(ProfileOwner, "MX", 2), owner.Token);
        ProfileUpdate request = NewProfile(expected.Name, expected.Country, expected.Avatar);

        _ = client.UpdateProfile(request, owner.Token);

        using VertigoDatabaseContext database = lab.Open(runtime: true);
        Assert.Equal(expected, ReadProfile(database, owner.PlayerId));
    }

    [SqlServerTheory]
    [InlineData("oversize", ServiceErrorCodes.InvalidData)]
    [InlineData("characters", ServiceErrorCodes.InvalidData)]
    [InlineData("revoked", ServiceErrorCodes.Unauthorized)]
    public async Task UpdateProfile_RejectedEdit_ReturnsPublicFault(string scenario, string expected)
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            lab.RuntimeConnection);
        var (owner, _) = SeedProfiles(host);
        ProfileUpdate request = RejectedEdit(scenario);
        AccountClient client = new(new ServiceCaller(host.Transport));
        RevokeBeforeEdit(scenario, host, owner);

        string error = client.UpdateProfile(request, owner.Token).ErrorCode;

        Assert.Equal(expected, error);
    }

    [SqlServerTheory]
    [InlineData("duplicate")]
    [InlineData("oversize")]
    [InlineData("characters")]
    [InlineData("avatar")]
    [InlineData("country")]
    [InlineData("revoked")]
    public async Task UpdateProfile_RejectedEdit_PreservesBothPersistedProfiles(string scenario)
    {
        using MigrationDatabase lab = new();
        lab.Prepare();
        await using LobbyHarness host = await LobbyHarness.StartDirectoryAsync(new PagingCommandRecorder(),
            lab.RuntimeConnection);
        var (owner, peer) = SeedProfiles(host);
        ProfileUpdate request = RejectedEdit(scenario);
        AccountClient client = new(new ServiceCaller(host.Transport));
        RevokeBeforeEdit(scenario, host, owner);

        _ = client.UpdateProfile(request, owner.Token);

        using VertigoDatabaseContext database = lab.Open(runtime: true);
        Assert.Equal(((ProfileOwner, "MX", (int?)2), (ProfilePeer, "JP", (int?)5)),
            (ReadProfile(database, owner.PlayerId), ReadProfile(database, peer.PlayerId)));
    }

    private static (AuthenticatedSession Owner, AuthenticatedSession Peer) SeedProfiles(LobbyHarness host)
    {
        AuthenticatedSession owner = host.RegisterPlayer();
        AuthenticatedSession peer = host.RegisterPlayer();
        AccountClient client = new(new ServiceCaller(host.Transport));
        _ = client.UpdateProfile(NewProfile(ProfileOwner, "MX", 2), owner.Token);
        _ = client.UpdateProfile(NewProfile(ProfilePeer, "JP", 5), peer.Token);
        return (owner, peer);
    }

    private static (string, string?, int?) ReadProfile(VertigoDatabaseContext database, Guid playerId)
    {
        Player player = database.Players.AsNoTracking().Single(player => player.PlayerId == playerId);
        return (player.Username, player.CountryCode, player.AvatarId);
    }

    private static ProfileUpdate RejectedEdit(string scenario)
    {
        return scenario switch
        {
            "duplicate" => NewProfile(ProfilePeer, "CL", 6),
            "oversize" => NewProfile(new string('a', RegistrationRules.UsernameMaximumLength + 1), "CL", 6),
            "characters" => NewProfile("Tower'Name", "CL", 6),
            "avatar" => NewProfile("ChangedTower", "CL", 999),
            "country" => NewProfile("ChangedTower", "ZZ", 6),
            _ => NewProfile("ChangedTower", "CL", 6)
        };
    }

    private static ProfileUpdate NewProfile(string name, string country, int? avatar)
    {
        return new ProfileUpdate { Username = name, CountryCode = country, AvatarId = avatar };
    }

    private static void RevokeBeforeEdit(string scenario, LobbyHarness host, AuthenticatedSession owner)
    {
        if (scenario == "revoked")
        {
            AuthClient auth = new(new ServiceCaller(host.Transport));
            _ = auth.Logout(owner.Token);
        }
    }
}

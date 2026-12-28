using System.ServiceModel;
using Microsoft.Extensions.DependencyInjection;
using Vertigo.Client.Networking.Proxies;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.CrossCutting.Recovery;
using Vertigo.Server.DataAccess.Contexts;
using Vertigo.Server.DataAccess.Entities.Identity;
using Vertigo.Server.PlayerManagement.Authentication.Models;
using Vertigo.Server.Matchmaking.Tests.Transport;
using Vertigo.Testing;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class LobbyCoverageNetTcpTests
{
    [Fact]
    public async Task StartMatch_ReadinessWithdrawn_RejectsUntilPlayerIsReadyAgain()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession[] players = Register(host, 2);
        string code = PrepareRoom(host.Channel, players, ready: true);

        host.Channel.SetReady(code, false, players[1].Token);
        var rejection = ReadFault(() => host.Channel.StartMatch(code, players[0].Token));
        bool waiting = !host.Channel.GetPreparation(code, players[0].Token).IsInGame;
        host.Channel.SetReady(code, true, players[1].Token);
        LobbyPreparation started = host.Channel.StartMatch(code, players[0].Token);

        Assert.Equal((ServiceErrorCodes.LobbyNotReady, ServiceMessageKeys.LobbyNotReady, true, true),
            (rejection.Code, rejection.Message, waiting, started.IsInGame));
    }

    [Fact]
    public async Task StartMatch_SixReadyPlayers_DeliversOnlyEachPlayersPrivateHand()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession[] players = Register(host, 6);
        string code = PrepareRoom(host.Channel, players, ready: true);

        LobbyPreparation game = host.Channel.StartMatch(code, players[0].Token);
        MatchPrivateHand[] hands = players.Select(player => host.Channel.GetMatchPrivateHand(code, player.Token))
            .ToArray();

        Assert.Equal(players.Select(player => (player.PlayerId, game.MatchId, 10)),
            hands.Select(hand => (hand.PlayerId, hand.MatchId, hand.Cards.Count)));
    }

    [Fact]
    public async Task StartMatch_SixReadyPlayers_KeepsPrivateHandsDisjoint()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession[] players = Register(host, 6);
        string code = PrepareRoom(host.Channel, players, ready: true);

        _ = host.Channel.StartMatch(code, players[0].Token);
        int[] dealt = players.SelectMany(player => host.Channel.GetMatchPrivateHand(code, player.Token).Cards)
            .ToArray();

        Assert.Equal(60, dealt.Distinct().Count());
    }

    [Fact]
    public async Task StartMatch_HostTransferred_OnlySuccessorCanStart()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession[] players = Register(host, 3);
        string code = PrepareRoom(host.Channel, players, ready: true);
        _ = host.Channel.LeaveLobby(code, players[0].Token);
        Guid successor = host.Channel.GetPreparation(code, players[1].Token).HostPlayerId;

        var rejected = ReadFault(() => host.Channel.StartMatch(code, players[2].Token));
        LobbyPreparation started = host.Channel.StartMatch(code, players[1].Token);

        Assert.Equal((players[1].PlayerId, ServiceErrorCodes.LobbyNotHost, ServiceMessageKeys.LobbyNotHost, true),
            (successor, rejected.Code, rejected.Message, started.IsInGame));
    }

    [Fact]
    public async Task StartMatch_FirstJournalWriteFails_KeepsLobbyWaiting()
    {
        var result = await TryStartWithBlockedJournal();

        Assert.True(result.IsUnpublished);
    }

    [Fact]
    public async Task StartMatch_FirstJournalWriteFails_LogsSanitizedStorageFailure()
    {
        var result = await TryStartWithBlockedJournal();

        Assert.True(result.HasSafeDiagnostic);
    }

    [Fact]
    public async Task SendLobbyInvitations_TwoEligibleRecipients_OnlyTheyReceivePendingInvitation()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession[] players = Register(host, 4);
        string code = host.Channel.CreateLobby(false, 3, players[0].Token);
        LobbyInvitationClient invitations = PrepareInvitations(host, players, 2);

        _ = invitations.SendLobbyInvitations(code, [players[1].PlayerId, players[2].PlayerId], players[0].Token);
        string[] received = players.Skip(1).Select(player => RenderInvitations(invitations, player.Token)).ToArray();

        Assert.Equal(new[] { code, code, string.Empty }, received);
    }

    [Fact]
    public async Task DeclineLobbyInvitation_ValidInvitation_RemovesPendingWithoutAssigningSeat()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession[] players = Register(host, 2);
        string code = host.Channel.CreateLobby(false, 2, players[0].Token);
        LobbyInvitationClient invitations = PrepareInvitations(host, players, 1);
        SendInvitation(invitations, code, players);
        string roster = ReadRoster(host, code);

        bool declined = invitations.DeclineLobbyInvitation(code, players[1].Token).Value;
        string pending = RenderInvitations(invitations, players[1].Token);

        Assert.Equal((true, string.Empty, roster), (declined, pending, ReadRoster(host, code)));
    }

    [Theory]
    [InlineData("full", ServiceErrorCodes.LobbyFull, ServiceMessageKeys.LobbyFull)]
    [InlineData("blocked", ServiceErrorCodes.LobbyEntryNotAllowed, ServiceMessageKeys.LobbyEntryNotAllowed)]
    public async Task JoinLobby_InvitationNoLongerEligible_RejectsWithoutChangingRoster(string scenario,
        string error, string message)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession[] players = Register(host, 3);
        string code = host.Channel.CreateLobby(false, 2, players[0].Token);
        LobbyInvitationClient invitations = PrepareInvitations(host, players, 1);
        SendInvitation(invitations, code, players);
        if (scenario == "full")
        {
            _ = host.Channel.JoinLobby(code, players[2].Token);
        }
        else
        {
            SeedBlock(host, players[0], players[1]);
        }
        string roster = ReadRoster(host, code);

        var fault = ReadFault(() => host.Channel.JoinLobby(code, players[1].Token));

        Assert.Equal((error, message, roster, true), (fault.Code, fault.Message, ReadRoster(host, code),
            host.Channel.GetCurrentLobby(players[1].Token) is null));
    }

    [Fact]
    public async Task GetPublicLobbiesPage_EmptyDirectory_ReturnsNoRooms()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession viewer = host.RegisterPlayer();
        DirectoryPageRequest<PublicLobbiesCursor> request = new();

        var page = host.Channel.GetPublicLobbiesPage(request, viewer.Token);

        Assert.Empty(page.Items);
    }

    [Theory]
    [InlineData("full", ServiceErrorCodes.LobbyFull, ServiceMessageKeys.LobbyFull)]
    [InlineData("started", ServiceErrorCodes.LobbyAlreadyStarted, ServiceMessageKeys.LobbyAlreadyStarted)]
    [InlineData("blocked", ServiceErrorCodes.LobbyEntryNotAllowed, ServiceMessageKeys.LobbyEntryNotAllowed)]
    [InlineData("blocked-reverse", ServiceErrorCodes.LobbyEntryNotAllowed, ServiceMessageKeys.LobbyEntryNotAllowed)]
    [InlineData("revoked", ServiceErrorCodes.Unauthorized, ServiceMessageKeys.Unauthorized)]
    public async Task JoinLobby_RejectedAdmission_LeavesRosterAndCapacityUnchanged(string scenario,
        string error, string message)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession[] players = Register(host, 3);
        string code = PrepareRejectedAdmission(host, players, scenario);
        string roster = ReadRoster(host, code);

        var fault = ReadFault(() => host.Channel.JoinLobby(code, players[2].Token));

        Assert.Equal((error, message, roster), (fault.Code, fault.Message, ReadRoster(host, code)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task LeaveLobby_RevokedOrForeignSession_PreservesRoster(bool revoked)
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession[] players = Register(host, 3);
        string code = PrepareRoom(host.Channel, players[..2], ready: false);
        string roster = ReadRoster(host, code);
        if (revoked)
        {
            Revoke(host, players[1]);
        }

        bool left = false;
        var fault = ReadFault(() => left = host.Channel.LeaveLobby(code, players[revoked ? 1 : 2].Token));

        Assert.Equal((false, revoked ? ServiceErrorCodes.Unauthorized : null, roster),
            (left, fault.Code, ReadRoster(host, code)));
    }

    [Fact]
    public async Task JoinLobby_FullRoom_DoesNotReportTechnicalFailure()
    {
        await using LobbyHarness host = await LobbyHarness.StartAsync();
        AuthenticatedSession[] players = Register(host, 3);
        string code = PrepareRoom(host.Channel, players[..2], ready: false);
        int[] failureEvents = [2102, 2107, 2108, 2109];

        _ = ReadFault(() => host.Channel.JoinLobby(code, players[2].Token));

        Assert.Empty(failureEvents.SelectMany(host.Log.Messages));
    }

    private static AuthenticatedSession[] Register(LobbyHarness host, int count)
    {
        return Enumerable.Range(0, count).Select(_ => host.RegisterPlayer()).ToArray();
    }

    private static string PrepareRoom(ILobbyService lobby, AuthenticatedSession[] players, bool ready)
    {
        string code = lobby.CreateLobby(true, players.Length, players[0].Token);
        foreach (AuthenticatedSession player in players.Skip(1))
        {
            lobby.JoinLobby(code, player.Token);
        }

        if (ready)
        {
            foreach (AuthenticatedSession player in players)
            {
                lobby.SetReady(code, true, player.Token);
            }
        }

        return code;
    }

    private static string PrepareRejectedAdmission(LobbyHarness host, AuthenticatedSession[] players, string scenario)
    {
        string code = PrepareRoom(host.Channel, players[..2], ready: scenario == "started");
        switch (scenario)
        {
            case "started":
                _ = host.Channel.StartMatch(code, players[0].Token);
                break;
            case "blocked":
                _ = host.Channel.LeaveLobby(code, players[1].Token);
                SeedBlock(host, players[0], players[2]);
                break;
            case "blocked-reverse":
                _ = host.Channel.LeaveLobby(code, players[1].Token);
                SeedBlock(host, players[2], players[0]);
                break;
            case "revoked":
                _ = host.Channel.LeaveLobby(code, players[1].Token);
                Revoke(host, players[2]);
                break;
        }

        return code;
    }

    private static void SeedBlock(LobbyHarness host, AuthenticatedSession owner, AuthenticatedSession target)
    {
        using IServiceScope scope = host.Services.CreateScope();
        VertigoDatabaseContext database = scope.ServiceProvider.GetRequiredService<VertigoDatabaseContext>();
        database.BlockedPlayers.Add(new BlockedPlayer
        {
            BlockId = Guid.NewGuid(),
            PlayerBlockerId = owner.PlayerId,
            PlayerBlockedId = target.PlayerId,
            CreatedAt = DateTime.UtcNow
        });
        database.SaveChanges();
    }

    private static void Revoke(LobbyHarness host, AuthenticatedSession player)
    {
        AuthClient client = new(new ServiceCaller(host.Transport));
        if (!client.Logout(player.Token).Value)
        {
            throw new InvalidOperationException("The fixture did not revoke the registered session.");
        }
    }

    private static LobbyInvitationClient PrepareInvitations(LobbyHarness host, AuthenticatedSession[] players,
        int recipients)
    {
        IFriendshipNotifier notifier = host.Services.GetRequiredService<IFriendshipNotifier>();
        foreach (AuthenticatedSession player in players.Skip(1))
        {
            notifier.Subscribe(player.PlayerId, new OnlineRecipient(), player.PlayerId.ToString("N"));
        }

        foreach (AuthenticatedSession player in players.Skip(1).Take(recipients))
        {
            host.SeedFriendship(players[0].PlayerId, player.PlayerId);
        }

        return new(new ServiceCaller(host.Transport));
    }

    private static void SendInvitation(LobbyInvitationClient invitations, string code, AuthenticatedSession[] players)
    {
        var invited = invitations.SendLobbyInvitations(code, [players[1].PlayerId], players[0].Token);
        if (!TestValue.Require(invited.Value).Contains(players[1].PlayerId))
        {
            throw new InvalidOperationException("The fixture did not establish the pending invitation.");
        }
    }

    private static string RenderInvitations(LobbyInvitationClient invitations, string token)
    {
        return string.Join(',', TestValue.Require(invitations.GetPendingLobbyInvitations(token).Value)
            .Select(entry => entry.LobbyCode));
    }

    private static string ReadRoster(LobbyHarness host, string code)
    {
        ILobbyDirectory directory = host.Services.GetRequiredService<ILobbyDirectory>();
        LobbyOverview room = TestValue.Require(directory.FindLobby(code));
        return room.MaxPlayers + ":" + string.Join(',', room.Members.Select(member => member.PlayerId).Order());
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(32, false)]
    public async Task CreateLobby_CollidingCodes_AllocatesOnlyAvailableCodes(int collisions, bool canCreate)
    {
        const string existing = "ABCD23";
        const string available = "EFGH24";
        Queue<string> codes = new(Enumerable.Repeat(existing, collisions + 1).Append(available));
        await using LobbyHarness host = await LobbyHarness.StartWithCertificateAsync(TestCertificates.Valid,
            services => services.AddSingleton<Func<string>>(() => codes.Dequeue()));
        AuthenticatedSession[] players = Register(host, 3);
        ILobbyService channel = host.Channel;
        _ = channel.CreateLobby(true, 2, players[0].Token);
        DirectoryPageRequest<PublicLobbiesCursor> page = new();

        string? assigned = null;
        var fault = ReadFault(() => assigned = channel.CreateLobby(true, 2, players[1].Token));
        string[] listed = channel.GetPublicLobbiesPage(page, players[2].Token).Items
            .Select(room => room.LobbyCode).OrderBy(code => code, StringComparer.Ordinal).ToArray();
        string? later = canCreate ? null : channel.CreateLobby(true, 2, players[1].Token);

        Assert.Equal((canCreate ? available : null, canCreate ? null : ServiceErrorCodes.LobbyCodeUnavailable,
            canCreate ? null : ServiceMessageKeys.LobbyCodeUnavailable, canCreate ? existing + "," + available
                : existing, canCreate ? null : available),
            (assigned, fault.Code, fault.Message, string.Join(',', listed), later));
    }

    private static (string? Code, string? Message) ReadFault(Action operation)
    {
        var fault = (Record.Exception(operation) as FaultException<ServiceFault>)?.Detail;
        return (fault?.ErrorCode, fault?.MessageKey);
    }

    private static async Task<(bool IsUnpublished, bool HasSafeDiagnostic)> TryStartWithBlockedJournal()
    {
        DirectoryInfo storage = Directory.CreateTempSubdirectory();
        try
        {
            using RecoveryDirectory journal = new(storage.FullName);
            await using LobbyHarness host = await LobbyHarness.StartAsync(recovery: journal);
            AuthenticatedSession[] players = Register(host, 2);
            string code = PrepareRoom(host.Channel, players, ready: true);
            string matchStorage = Path.Combine(storage.FullName, "matches-v1");
            Directory.Delete(matchStorage);
            File.WriteAllText(matchStorage, string.Empty);

            var fault = ReadFault(() => host.Channel.StartMatch(code, players[0].Token));
            LobbyPreparation current = host.Channel.GetPreparation(code, players[0].Token);

            bool unpublished = fault == (ServiceErrorCodes.UnexpectedError, ServiceMessageKeys.Unexpected)
                && !current.IsInGame && current.MatchId == Guid.Empty;
            return (unpublished, HasSafeStorageDiagnostic(host, storage.FullName));
        }
        finally
        {
            storage.Delete(recursive: true);
        }
    }

    private static bool HasSafeStorageDiagnostic(LobbyHarness host, string privateDirectory)
    {
        string[] entries = host.Log.Messages(2108).ToArray();
        return entries.Length == 1 && entries[0].Contains("StartMatch", StringComparison.Ordinal)
            && !entries[0].Contains(privateDirectory, StringComparison.Ordinal);
    }
    private sealed class OnlineRecipient : IFriendshipCallback
    {
        public void Notify(FriendshipNotification notification)
        {
        }
    }
}

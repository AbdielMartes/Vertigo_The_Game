using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class LobbyMembershipTests
{
    [Fact]
    public void Contains_WaitingParticipant_ReturnsTrue()
    {
        Guid playerId = Guid.NewGuid();
        LobbyState lobby = CreateLobby(playerId);

        bool member = lobby.HasMember(playerId);

        Assert.True(member);
    }

    [Fact]
    public void DisconnectSession_InGame_ConfirmsHasMember()
    {
        Guid playerId = Guid.NewGuid();
        LobbyState lobby = CreateLobby(playerId);
        lobby.StartMatch(Guid.NewGuid());

        lobby.DisconnectSession("session-1");

        Assert.True(lobby.HasMember(playerId));
    }

    [Fact]
    public void DisconnectSession_InGame_ConfirmsIsInGame()
    {
        Guid playerId = Guid.NewGuid();
        LobbyState lobby = CreateLobby(playerId);
        lobby.StartMatch(Guid.NewGuid());

        lobby.DisconnectSession("session-1");

        Assert.True(lobby.ToPreparation().IsInGame);
    }

    [Fact]
    public void Remove_WaitingParticipant_ReleasesMembership()
    {
        Guid playerId = Guid.NewGuid();
        LobbyState lobby = CreateLobby(playerId);

        lobby.Remove(playerId);

        Assert.False(lobby.HasMember(playerId));
    }

    private static LobbyState CreateLobby(Guid playerId)
    {
        LobbyState lobby = new(new LobbySettings
        {
            LobbyCode = "ABC234",
            HostPlayerId = playerId,
            IsPublic = true,
            MaxPlayers = 4,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
        LobbyMember member = new() { PlayerId = playerId, Username = "test" };
        lobby.AddOrReplace(new LobbyConnection(member, new CallbackStub(), "session-1"));
        return lobby;
    }

    private sealed class CallbackStub : ILobbyCallback
    {
        public void Notify(LobbyNotification notification)
        {
        }
    }
}

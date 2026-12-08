using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class LobbyDisconnectionTests
{
    [Fact]
    public void DisconnectSession_InGame_MatchesDisconnected()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "host-channel");
        Add(lobby, other, "other-channel");
        lobby.StartMatch(Guid.NewGuid());

        List<Guid> disconnected = lobby.DisconnectSession("host-channel");

        Assert.Equal(new[] { host }, disconnected);
    }

    [Fact]
    public void DisconnectSession_InGame_MatchesHostPlayerId()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "host-channel");
        Add(lobby, other, "other-channel");
        lobby.StartMatch(Guid.NewGuid());

        _ = lobby.DisconnectSession("host-channel");

        Assert.Equal(host, lobby.HostPlayerId);
    }

    [Fact]
    public void DisconnectSession_InGame_ConfirmsHasMember()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "host-channel");
        Add(lobby, other, "other-channel");
        lobby.StartMatch(Guid.NewGuid());

        _ = lobby.DisconnectSession("host-channel");

        Assert.True(lobby.HasMember(host));
    }

    [Fact]
    public void DisconnectSession_InGame_ConfirmsLobbyHasMember()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "host-channel");
        Add(lobby, other, "other-channel");
        lobby.StartMatch(Guid.NewGuid());

        _ = lobby.DisconnectSession("host-channel");
        _ = lobby.HasMember(host);

        Assert.True(lobby.HasMember(other));
    }

    [Fact]
    public void DisconnectSession_InGame_MatchesRevision()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "host-channel");
        Add(lobby, other, "other-channel");
        lobby.StartMatch(Guid.NewGuid());
        long revision = lobby.Revision;

        _ = lobby.DisconnectSession("host-channel");
        _ = lobby.HasMember(host);
        _ = lobby.HasMember(other);

        Assert.Equal(revision + 1, lobby.Revision);
    }

    [Fact]
    public void DisconnectSession_InGame_IncludesHost()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "host-channel");
        Add(lobby, other, "other-channel");
        lobby.StartMatch(Guid.NewGuid());

        _ = lobby.DisconnectSession("host-channel");
        _ = lobby.HasMember(host);
        _ = lobby.HasMember(other);

        Assert.Contains(host, lobby.ToPreparation().DisconnectedPlayerIds);
    }

    [Fact]
    public void DisconnectSession_InGame_RejectsIsSuspended()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "host-channel");
        Add(lobby, other, "other-channel");
        lobby.StartMatch(Guid.NewGuid());

        _ = lobby.DisconnectSession("host-channel");
        _ = lobby.HasMember(host);
        _ = lobby.HasMember(other);
        _ = lobby.ToPreparation().DisconnectedPlayerIds;

        Assert.False(lobby.ToPreparation().IsSuspended);
    }

    [Fact]
    public void DisconnectSession_AllMembers_ConfirmsIsSuspended()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "a");
        Add(lobby, other, "b");
        lobby.StartMatch(Guid.NewGuid());
        lobby.DisconnectSession("a");
        lobby.DisconnectSession("b");

        Assert.True(lobby.ToPreparation().IsSuspended);
    }

    [Fact]
    public void DisconnectSession_AllMembers_MatchesDisconnectedPlayerIds()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "a");
        Add(lobby, other, "b");
        lobby.StartMatch(Guid.NewGuid());
        lobby.DisconnectSession("a");
        lobby.DisconnectSession("b");

        Assert.Equal(2, lobby.ToPreparation().DisconnectedPlayerIds.Count);
    }

    [Fact]
    public void AddOrReplace_LateCloseOfOldChannel_ReportsNoDisconnects()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "old-channel");
        Add(lobby, other, "other-channel");
        lobby.StartMatch(Guid.NewGuid());
        lobby.DisconnectSession("old-channel");
        Add(lobby, host, "new-channel");
        long revision = lobby.Revision;

        List<Guid> stale = lobby.DisconnectSession("old-channel");

        Assert.Empty(stale);
    }

    [Fact]
    public void AddOrReplace_LateCloseOfOldChannel_PreservesRevision()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "old-channel");
        Add(lobby, other, "other-channel");
        lobby.StartMatch(Guid.NewGuid());
        lobby.DisconnectSession("old-channel");
        Add(lobby, host, "new-channel");
        long revision = lobby.Revision;

        List<Guid> stale = lobby.DisconnectSession("old-channel");

        Assert.Equal(revision, lobby.Revision);
    }

    [Fact]
    public void AddOrReplace_LateCloseOfOldChannel_KeepsPlayerConnected()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "old-channel");
        Add(lobby, other, "other-channel");
        lobby.StartMatch(Guid.NewGuid());
        lobby.DisconnectSession("old-channel");
        Add(lobby, host, "new-channel");
        long revision = lobby.Revision;

        List<Guid> stale = lobby.DisconnectSession("old-channel");

        Assert.DoesNotContain(host, lobby.ToPreparation().DisconnectedPlayerIds);
    }

    [Fact]
    public void DisconnectSession_DuplicateNotification_RejectsDuplicate()
    {
        Guid host = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "channel");
        lobby.StartMatch(Guid.NewGuid());
        lobby.DisconnectSession("channel");

        Assert.Empty(lobby.DisconnectSession("channel"));
    }

    [Fact]
    public void DisconnectSession_DuplicateNotification_DoesNotAdvanceRevision()
    {
        Guid host = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "channel");
        lobby.StartMatch(Guid.NewGuid());
        lobby.DisconnectSession("channel");
        long revision = lobby.Revision;

        lobby.DisconnectSession("channel");

        Assert.Equal(revision, lobby.Revision);
    }

    [Fact]
    public void DisconnectSession_ReplacedChannel_LeavesEmptyDisconnectSession()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "first");
        Add(lobby, other, "second");
        lobby.StartMatch(Guid.NewGuid());
        Add(lobby, host, "replacement");

        Assert.Empty(lobby.DisconnectSession("first"));
    }

    [Fact]
    public void DisconnectSession_ReplacedChannel_MatchesRevision()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "first");
        Add(lobby, other, "second");
        lobby.StartMatch(Guid.NewGuid());
        Add(lobby, host, "replacement");
        long revision = lobby.Revision;

        _ = lobby.DisconnectSession("first");

        Assert.Equal(revision, lobby.Revision);
    }

    [Fact]
    public void DisconnectSession_ReplacedChannel_MatchesHostPlayerId()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "first");
        Add(lobby, other, "second");
        lobby.StartMatch(Guid.NewGuid());
        Add(lobby, host, "replacement");

        _ = lobby.DisconnectSession("first");

        Assert.Equal(host, lobby.HostPlayerId);
    }

    [Fact]
    public void DisconnectSession_ReplacedChannel_ConfirmsHasMember()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "first");
        Add(lobby, other, "second");
        lobby.StartMatch(Guid.NewGuid());
        Add(lobby, host, "replacement");

        _ = lobby.DisconnectSession("first");

        Assert.True(lobby.HasMember(host));
    }

    [Fact]
    public void DisconnectSession_ReplacedChannel_ConfirmsLobbyHasMember()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = NewLobby(host);
        Add(lobby, host, "first");
        Add(lobby, other, "second");
        lobby.StartMatch(Guid.NewGuid());
        Add(lobby, host, "replacement");

        _ = lobby.DisconnectSession("first");
        _ = lobby.HasMember(host);

        Assert.True(lobby.HasMember(other));
    }

    private static LobbyState NewLobby(Guid host)
    {
        return new LobbyState(new LobbySettings
        {
            LobbyCode = "ABCDEF",
            HostPlayerId = host,
            IsPublic = true,
            MaxPlayers = 6,
            CreatedAtUtc = DateTimeOffset.UtcNow
        });
    }

    private static void Add(LobbyState lobby, Guid id, string channel)
    {
        LobbyMember member = new() { PlayerId = id, Username = channel };
        lobby.AddOrReplace(new LobbyConnection(member, new CallbackStub(), channel));
    }

    private sealed class CallbackStub : ILobbyCallback
    {
        public void Notify(LobbyNotification notification)
        {
        }
    }
}

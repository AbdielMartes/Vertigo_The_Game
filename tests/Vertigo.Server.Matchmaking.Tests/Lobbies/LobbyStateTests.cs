using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Models;
using Vertigo.Server.Matchmaking.Lobbies;

namespace Vertigo.Server.Matchmaking.Tests.Lobbies;

public sealed class LobbyStateTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void Constructor_InvalidMaxPlayers_ThrowsArgumentOutOfRangeException(int maxPlayers)
    {
        LobbySettings settings = new()
        {
            LobbyCode = "ABC234",
            HostPlayerId = Guid.NewGuid(),
            IsPublic = true,
            MaxPlayers = maxPlayers,
            CreatedAtUtc = DateTimeOffset.UnixEpoch
        };

        ArgumentOutOfRangeException error = Assert.Throws<ArgumentOutOfRangeException>(() => new LobbyState(settings));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void Constructor_InvalidMaxPlayers_MatchesParamName(int maxPlayers)
    {
        LobbySettings settings = new()
        {
            LobbyCode = "ABC234",
            HostPlayerId = Guid.NewGuid(),
            IsPublic = true,
            MaxPlayers = maxPlayers,
            CreatedAtUtc = DateTimeOffset.UnixEpoch
        };

        ArgumentOutOfRangeException error = (ArgumentOutOfRangeException)(Record.Exception(() =>
            new LobbyState(settings)))!;

        Assert.Equal(nameof(settings), error.ParamName);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(7)]
    public void Constructor_InvalidMaxPlayers_ErrorReportsOutcome(int maxPlayers)
    {
        LobbySettings settings = new()
        {
            LobbyCode = "ABC234",
            HostPlayerId = Guid.NewGuid(),
            IsPublic = true,
            MaxPlayers = maxPlayers,
            CreatedAtUtc = DateTimeOffset.UnixEpoch
        };

        ArgumentOutOfRangeException error = (ArgumentOutOfRangeException)(Record.Exception(() =>
            new LobbyState(settings)))!;

        _ = nameof(settings);

        Assert.Contains("MaxPlayers must be between 2 and 6.", error.Message);
    }

    [Fact]
    public void ToPreparation_OverHistoryLimit_KeepsMostRecentEvents()
    {
        Guid host = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        DateTimeOffset timestamp = DateTimeOffset.UnixEpoch;

        for (int index = 0; index <= LobbyChatMessage.MaximumHistoryLength / 2; index++)
        {
            LobbyMember member = new() { PlayerId = Guid.NewGuid(), Username = "Guest", IsGuest = true };
            lobby.AddOrReplace(new LobbyConnection(member, null, string.Empty), timestamp);
            lobby.Remove(member.PlayerId, timestamp);
        }

        LobbyPreparation preparation = lobby.ToPreparation();

        Assert.Equal(Enumerable.Range(3, LobbyChatMessage.MaximumHistoryLength).Select(sequence => (long)sequence),
            preparation.ParticipantHistory?.Select(message => message.TimelineOrder));
    }

    [Fact]
    public void Remove_Host_ConfirmsRemove()
    {
        Guid host = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "a");
        Add(lobby, second, "b");
        Add(lobby, third, "c");

        Assert.True(lobby.Remove(host));
    }

    [Fact]
    public void Remove_Host_MatchesHostPlayerId()
    {
        Guid host = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "a");
        Add(lobby, second, "b");
        Add(lobby, third, "c");

        _ = lobby.Remove(host);

        Assert.Equal(second, lobby.HostPlayerId);
    }

    [Fact]
    public void Remove_Host_RejectsHasMember()
    {
        Guid host = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "a");
        Add(lobby, second, "b");
        Add(lobby, third, "c");

        _ = lobby.Remove(host);

        Assert.False(lobby.HasMember(host));
    }

    [Fact]
    public void Remove_Host_ConfirmsHasMember()
    {
        Guid host = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "a");
        Add(lobby, second, "b");
        Add(lobby, third, "c");

        _ = lobby.Remove(host);
        _ = lobby.HasMember(host);

        Assert.True(lobby.HasMember(third));
    }

    [Fact]
    public void RemoveSession_MixedChannels_MatchesRemoved()
    {
        Guid host = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "first");
        Add(lobby, second, "second");
        Add(lobby, third, "third");

        List<Guid> removed = lobby.RemoveSession("second");

        Assert.Equal(new[] { second }, removed);
    }

    [Fact]
    public void RemoveSession_MixedChannels_ConfirmsHasMember()
    {
        Guid host = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "first");
        Add(lobby, second, "second");
        Add(lobby, third, "third");

        _ = lobby.RemoveSession("second");

        Assert.True(lobby.HasMember(host));
    }

    [Fact]
    public void RemoveSession_MixedChannels_ConfirmsLobbyHasMember()
    {
        Guid host = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "first");
        Add(lobby, second, "second");
        Add(lobby, third, "third");

        _ = lobby.RemoveSession("second");
        _ = lobby.HasMember(host);

        Assert.True(lobby.HasMember(third));
    }

    [Fact]
    public void CancelInvitation_MultipleInvitations_ConfirmsCancelInvitation()
    {
        LobbyState lobby = CreateLobby(Guid.NewGuid());
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        lobby.Invite(first, Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        lobby.Invite(second, Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        Assert.True(lobby.CancelInvitation(first));
    }

    [Fact]
    public void CancelInvitation_MultipleInvitations_RejectsIsInvited()
    {
        LobbyState lobby = CreateLobby(Guid.NewGuid());
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        lobby.Invite(first, Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        lobby.Invite(second, Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        _ = lobby.CancelInvitation(first);

        Assert.False(lobby.IsInvited(first));
    }

    [Fact]
    public void CancelInvitation_MultipleInvitations_ConfirmsIsInvited()
    {
        LobbyState lobby = CreateLobby(Guid.NewGuid());
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        lobby.Invite(first, Guid.NewGuid(), DateTimeOffset.UnixEpoch);
        lobby.Invite(second, Guid.NewGuid(), DateTimeOffset.UnixEpoch);

        _ = lobby.CancelInvitation(first);
        _ = lobby.IsInvited(first);

        Assert.True(lobby.IsInvited(second));
    }

    [Fact]
    public void SetReady_NonMember_ReturnsFalse()
    {
        Guid host = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");

        Assert.False(lobby.SetReady(Guid.NewGuid(), true));
    }

    [Fact]
    public void SetReady_NonMember_AcceptsHostAfterRejection()
    {
        Guid host = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");

        lobby.SetReady(Guid.NewGuid(), true);

        Assert.True(lobby.SetReady(host, true));
    }

    [Fact]
    public void SetReady_NonMember_UpdatesHostReadinessAfterRejection()
    {
        Guid host = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");

        lobby.SetReady(Guid.NewGuid(), true);
        lobby.SetReady(host, true);

        Assert.Contains(host, lobby.ToPreparation().ReadyPlayerIds);
    }

    [Fact]
    public void CanStartMatch_PlayerReadinessAndHost_RejectsCanStartMatch()
    {
        Guid host = Guid.NewGuid();
        _ = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");

        Assert.False(lobby.CanStartMatch(host));
    }

    [Fact]
    public void CanStartMatch_PlayerReadinessAndHost_RejectsLobbyCanStartMatch()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");
        _ = lobby.CanStartMatch(host);
        Add(lobby, other, "other");
        lobby.SetReady(host, true);

        Assert.False(lobby.CanStartMatch(host));
    }

    [Fact]
    public void CanStartMatch_PlayerReadinessAndHost_ConfirmsCanStartMatch()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");
        _ = lobby.CanStartMatch(host);
        Add(lobby, other, "other");
        lobby.SetReady(host, true);
        _ = lobby.CanStartMatch(host);
        lobby.SetReady(other, true);

        Assert.True(lobby.CanStartMatch(host));
    }

    [Fact]
    public void CanStartMatch_PlayerReadinessAndHost_RejectsOtherCanStartMatch()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");
        _ = lobby.CanStartMatch(host);
        Add(lobby, other, "other");
        lobby.SetReady(host, true);
        _ = lobby.CanStartMatch(host);
        lobby.SetReady(other, true);

        _ = lobby.CanStartMatch(host);

        Assert.False(lobby.CanStartMatch(other));
    }

    [Fact]
    public void CanStartMatch_PlayerReadinessAndHost_RejectsHostCanStartMatch()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");
        _ = lobby.CanStartMatch(host);
        Add(lobby, other, "other");
        lobby.SetReady(host, true);
        _ = lobby.CanStartMatch(host);
        lobby.SetReady(other, true);

        _ = lobby.CanStartMatch(host);
        _ = lobby.CanStartMatch(other);
        lobby.StartMatch(Guid.NewGuid());

        Assert.False(lobby.CanStartMatch(host));
    }

    [Fact]
    public void CanStartMatch_PlayerReadinessAndHost_ConfirmsIsInGame()
    {
        Guid host = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");
        _ = lobby.CanStartMatch(host);
        Add(lobby, other, "other");
        lobby.SetReady(host, true);
        _ = lobby.CanStartMatch(host);
        lobby.SetReady(other, true);

        _ = lobby.CanStartMatch(host);
        _ = lobby.CanStartMatch(other);
        lobby.StartMatch(Guid.NewGuid());
        _ = lobby.CanStartMatch(host);

        Assert.True(lobby.ToPreparation().IsInGame);
    }

    [Fact]
    public void Join_ExistingReadyVotes_ResetsVotes()
    {
        Guid host = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid third = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "a");
        Add(lobby, second, "b");
        lobby.SetReady(host, true);
        lobby.SetReady(second, true);

        Add(lobby, third, "c");

        Assert.Empty(lobby.ToPreparation().ReadyPlayerIds);
    }

    [Fact]
    public void Remove_ReadyPlayer_ExcludesDepartedPlayerFromPreparation()
    {
        Guid host = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");
        lobby.SetReady(host, true);

        lobby.Remove(host);

        Assert.Empty(lobby.ToPreparation().ReadyPlayerIds);
    }

    [Fact]
    public void ToPreparation_ConsecutiveChanges_ConfirmsInitial()
    {
        Guid host = Guid.NewGuid();
        Guid visitor = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        long initial = lobby.ToPreparation().Revision;
        Add(lobby, host, "first");
        long entered = lobby.ToPreparation().Revision;
        Add(lobby, visitor, "second");
        _ = lobby.ToPreparation().Revision;
        lobby.SetReady(host, true);
        _ = lobby.ToPreparation().Revision;
        lobby.Remove(host);
        _ = lobby.ToPreparation().Revision;

        Assert.True(initial < entered);
    }

    [Fact]
    public void ToPreparation_ConsecutiveChanges_ConfirmsEntered()
    {
        Guid host = Guid.NewGuid();
        Guid visitor = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        _ = lobby.ToPreparation().Revision;
        Add(lobby, host, "first");
        long entered = lobby.ToPreparation().Revision;
        Add(lobby, visitor, "second");
        long joined = lobby.ToPreparation().Revision;
        lobby.SetReady(host, true);
        _ = lobby.ToPreparation().Revision;
        lobby.Remove(host);
        _ = lobby.ToPreparation().Revision;

        Assert.True(entered < joined);
    }

    [Fact]
    public void ToPreparation_ConsecutiveChanges_ConfirmsJoined()
    {
        Guid host = Guid.NewGuid();
        Guid visitor = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        _ = lobby.ToPreparation().Revision;
        Add(lobby, host, "first");
        _ = lobby.ToPreparation().Revision;
        Add(lobby, visitor, "second");
        long joined = lobby.ToPreparation().Revision;
        lobby.SetReady(host, true);
        long ready = lobby.ToPreparation().Revision;
        lobby.Remove(host);
        _ = lobby.ToPreparation().Revision;

        Assert.True(joined < ready);
    }

    [Fact]
    public void ToPreparation_ConsecutiveChanges_ConfirmsReady()
    {
        Guid host = Guid.NewGuid();
        Guid visitor = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        _ = lobby.ToPreparation().Revision;
        Add(lobby, host, "first");
        _ = lobby.ToPreparation().Revision;
        Add(lobby, visitor, "second");
        _ = lobby.ToPreparation().Revision;
        lobby.SetReady(host, true);
        long ready = lobby.ToPreparation().Revision;
        lobby.Remove(host);
        long transferred = lobby.ToPreparation().Revision;

        Assert.True(ready < transferred);
    }

    [Fact]
    public void SetReady_SameValue_AcceptsSameValue()
    {
        Guid host = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");
        lobby.SetReady(host, true);

        Assert.True(lobby.SetReady(host, true));
    }

    [Fact]
    public void SetReady_SameValue_DoesNotAdvanceRevision()
    {
        Guid host = Guid.NewGuid();
        LobbyState lobby = CreateLobby(host);
        Add(lobby, host, "host");
        lobby.SetReady(host, true);
        long revision = lobby.Revision;

        lobby.SetReady(host, true);

        Assert.Equal(revision, lobby.Revision);
    }

    private static LobbyState CreateLobby(Guid host)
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

    private static void Add(LobbyState lobby, Guid playerId, string channel)
    {
        lobby.AddOrReplace(new LobbyConnection(
            new LobbyMember { PlayerId = playerId, Username = channel }, new CallbackStub(), channel));
    }

    private sealed class CallbackStub : ILobbyCallback
    {
        public void Notify(LobbyNotification notification)
        {
        }
    }
}

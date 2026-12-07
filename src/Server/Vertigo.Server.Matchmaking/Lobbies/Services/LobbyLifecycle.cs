using Vertigo.Contracts.Internal;

namespace Vertigo.Server.Matchmaking.Lobbies.Services;

public sealed class LobbyLifecycle
{
    private static readonly TimeSpan HostReconnectGrace = TimeSpan.FromSeconds(30);
    private readonly TimeProvider _timeProvider;
    private readonly IFriendshipNotifier _notifier;

    public LobbyLifecycle(TimeProvider timeProvider, IFriendshipNotifier notifier)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(notifier);
        _timeProvider = timeProvider;
        _notifier = notifier;
    }

    internal DateTimeOffset UtcNow => _timeProvider.GetUtcNow();

    internal LobbyCreation PrepareCreation(bool isPublic, int maxPlayers)
    {
        DateTimeOffset createdAtUtc = UtcNow;

        return new LobbyCreation(isPublic, maxPlayers, createdAtUtc);
    }

    internal Task WaitForHostReconnectAsync(CancellationToken cancellation)
    {
        return Task.Delay(HostReconnectGrace, _timeProvider, cancellation);
    }

    internal LobbyState CreateLobby(string lobbyCode, LobbyConnection host, LobbyCreation creation)
    {
        LobbySettings settings = new()
        {
            LobbyCode = lobbyCode,
            HostPlayerId = host.Member.PlayerId,
            IsPublic = creation.IsPublic,
            MaxPlayers = creation.MaxPlayers,
            CreatedAtUtc = creation.CreatedAtUtc
        };
        LobbyState lobby = new(settings);
        lobby.AddOrReplace(host, creation.CreatedAtUtc);

        return lobby;
    }

    internal void WithdrawInvitations(string lobbyCode, IReadOnlyList<Guid> invitedIds)
    {
        foreach (Guid invitedId in invitedIds)
        {
            _notifier.NotifyLobbyInvitationWithdrawn(invitedId, lobbyCode);
        }
    }
}

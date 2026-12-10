using Vertigo.Contracts.Internal;

namespace Vertigo.Server.Matchmaking.Lobbies.Services;

public sealed class LobbyLifecycle
{
    private static readonly TimeSpan HostReconnectGrace = TimeSpan.FromSeconds(30);
    private readonly TimeProvider _timeProvider;
    private readonly IFriendshipNotifier _notifier;
    private readonly Func<Guid, bool>? _hasMatchResultExpired;

    public LobbyLifecycle(TimeProvider timeProvider, IFriendshipNotifier notifier,
        Func<Guid, bool>? hasMatchResultExpired = null)
    {
        ArgumentNullException.ThrowIfNull(timeProvider);
        ArgumentNullException.ThrowIfNull(notifier);
        _timeProvider = timeProvider;
        _notifier = notifier;
        _hasMatchResultExpired = hasMatchResultExpired;
    }

    internal DateTimeOffset UtcNow => _timeProvider.GetUtcNow();

    internal bool HasMatchResultExpired(Guid matchId)
    {
        return _hasMatchResultExpired?.Invoke(matchId) == true;
    }

    internal LobbyCreation PrepareCreation(bool isPublic, int maxPlayers)
    {
        DateTimeOffset createdAtUtc = UtcNow;

        return new LobbyCreation(isPublic, maxPlayers, createdAtUtc);
    }

    internal Task WaitForHostReconnectAsync(CancellationToken cancellation)
    {
        return Task.Delay(HostReconnectGrace, _timeProvider, cancellation);
    }

    internal static LobbyState CreateLobby(string lobbyCode, LobbyConnection host, LobbyCreation creation)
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

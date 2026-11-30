using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Callbacks;

public sealed record PendingLobbyEvent
{
    public required LobbyCallbackHandler Origin { get; init; }

    public LobbyMember? Joined { get; init; }

    public Guid LeftPlayerId { get; init; }

    public LobbyChatMessage? Chat { get; init; }

    public LobbyPreparation? Preparation { get; init; }

    public MatchBoardChanged? BoardChange { get; init; }
}

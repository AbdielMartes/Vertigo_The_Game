namespace Vertigo.Contracts.Internal;

// The original request, allocated match identity and start time also form the journal header.
public sealed record MatchCreation
{
    private IReadOnlyList<Guid> _playerIds = Array.Empty<Guid>();

    public required Guid MatchId { get; init; }

    public required Guid LobbyInstanceId { get; init; }

    public required string LobbyCode { get; init; }

    public required Guid InitialHostPlayerId { get; init; }

    public required IReadOnlyList<Guid> PlayerIds
    {
        get => _playerIds;
        init => _playerIds = Array.AsReadOnly(value.ToArray());
    }

    public required DateTime CreatedAtUtc { get; init; }
}

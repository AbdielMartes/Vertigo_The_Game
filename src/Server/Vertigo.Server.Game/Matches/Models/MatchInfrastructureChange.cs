using System.Text.Json.Serialization;

namespace Vertigo.Server.Game.Matches.Models;

internal readonly record struct MatchInfrastructureChange(
    [property: JsonPropertyName("Available")] bool IsAvailable, DateTimeOffset ObservedAt);

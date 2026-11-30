namespace Vertigo.Server.Game.Matches.Models;

internal readonly record struct MatchInfrastructureChange(bool Available, DateTimeOffset ObservedAt);

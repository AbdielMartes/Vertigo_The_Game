using Vertigo.Client.Networking.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.MatchBoard.Smoke;

internal sealed record SmokeParticipant(ILobbyClient Lobby, UserSession Session);

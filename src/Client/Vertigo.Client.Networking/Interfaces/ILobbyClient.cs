using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Interfaces;

public interface ILobbyClient : IDisposable
{
    event EventHandler<LobbyMember>? PlayerJoined;

    event EventHandler<Guid>? PlayerLeft;

    event EventHandler<LobbyChatMessage>? MessageReceived;

    event EventHandler<LobbyPreparation>? PreparationChanged;

    event EventHandler<MatchBoardChanged>? MatchBoardUpdated;

    event EventHandler? ConnectionLost;

    event EventHandler? StateInvalidated;

    LobbyAdmission ReconnectMatch(MatchPresenceRequest request);

    MatchActionReceipt ConfirmMatchPresence(MatchPresenceRequest request);

    string CreateLobby(bool isPublic, int maxPlayers, string sessionToken);

    LobbyAdmission JoinLobby(string lobbyCode, string sessionToken);

    LobbyAdmission RecoverLobby(string lobbyCode, string sessionToken)
    {
        throw new NotSupportedException("Lobby recovery is not supported by this client.");
    }

    bool LeaveLobby(string lobbyCode, string sessionToken);

    bool LeaveMatch(MatchLeaveRequest request);

    List<LobbySummary> GetPublicLobbies();

    LobbyPreparation GetPreparation(string lobbyCode, string sessionToken);

    MatchSyncUpdate GetMatchUpdate(MatchSyncRequest request);

    MatchPrivateHand GetMatchPrivateHand(string lobbyCode, string sessionToken);

    MatchActionReceipt PlaceMatchCard(MatchPlaceRequest request);

    MatchActionReceipt DismantleMatchTower(MatchDismantleRequest request);

    MatchActionReceipt RecycleMatchModule(MatchRecycleRequest request);

    MatchActionReceipt UseMatchInversion(MatchInversionRequest request);

    MatchActionReceipt UseMatchMasterPlan(MatchMasterPlanRequest request);

    MatchActionReceipt VoteToExpelMatchPlayer(MatchExpulsionVoteRequest request);

    LobbyPreparation? GetCurrentLobby(string sessionToken);

    LobbyPreparation SetReady(string lobbyCode, bool isReady, string sessionToken);

    LobbyPreparation StartMatch(string lobbyCode, string sessionToken);

    void ReplayPendingEvents();

    void Disconnect();

    void Disconnect(long generation)
    {
        Disconnect();
    }

    DirectoryPage<LobbySummary, PublicLobbiesCursor> GetPublicLobbiesPage(
        DirectoryPageRequest<PublicLobbiesCursor> request, string sessionToken);
}

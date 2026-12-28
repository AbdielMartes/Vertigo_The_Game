namespace Vertigo.Contracts.Faults;

public static class ServiceMessageKeys
{
    public const string DirectoryPagingRequired = "Error.DirectoryPagingRequired";

    public const string UsernameAlreadyRegistered = "RegisterAccount.UsernameAlreadyRegistered";
    public const string EmailAlreadyRegistered = "RegisterAccount.EmailAlreadyRegistered";
    public const string InvalidRegistrationData = "RegisterAccount.ValidationSummary";
    public const string LobbyNotFound = "Lobby.NotFound";
    public const string LobbyFull = "Lobby.Full";
    public const string LobbyRegisteredHostRequired = "Lobby.RegisteredHostRequired";
    public const string LobbyAlreadyStarted = "Lobby.AlreadyStarted";
    public const string LobbyCodeUnavailable = "Lobby.CreateFailed";
    public const string InvalidLobbyCapacity = "Lobby.InvalidCapacity";
    public const string RankingCountryRequired = "Ranking.CountryRequired";
    public const string InvalidData = "ErrorInvalidData";
    public const string DependencyUnavailable = "Error.ServiceUnavailable";
    public const string Unexpected = "Error.Unknown";
    public const string UserNotFound = "ErrorUserNotFound";
    public const string InvalidCredentials = "ErrorInvalidCredentials";
    public const string FriendRequestAlreadySent = "Friends.RequestSent";
    public const string AlreadyFriends = "Friends.AlreadyFriends";
    public const string FriendshipBlocked = "Friends.RequestBlocked";
    public const string FriendRequestNotFound = "Notifications.FriendRequestNotFound";
    public const string LobbyEntryNotAllowed = "Lobby.EntryNotAllowed";
    public const string LobbyParticipantJoined = "Lobby.ParticipantJoined";
    public const string LobbyParticipantLeft = "Lobby.ParticipantLeft";
    public const string LobbyInviteNotAllowed = "InviteFriends.NotAllowed";
    public const string PlayerAlreadyInLobby = "Lobby.PlayerAlreadyInLobby";

    public const string LobbyNotMember = "Lobby.NotMember";
    public const string LobbyNotHost = "Lobby.NotHost";
    public const string LobbyNotReady = "Lobby.NotReady";
    public const string LobbyAlreadyInGame = "Lobby.AlreadyInGame";
    public const string MatchNotActive = "Match.Error.NotActive";

    public const string Unauthorized = "Authentication.Unauthorized";
    public const string ChatEmpty = "Chat.Empty";
    public const string ChatTooLong = "Chat.TooLong";
    public const string ChatInvalidCharacters = "Chat.InvalidCharacters";
    public const string ChatLanguageBlocked = "Chat.LanguageBlocked";
    public const string LobbyChatNotAllowed = "Lobby.ChatNotAllowed";

    public const string MatchNotYourTurn = "Match.Error.NotYourTurn";
    public const string MatchCardNotOwned = "Match.Error.CardNotOwned";
    public const string MatchInvalidPile = "Match.Error.InvalidPile";
    public const string MatchUnstablePlacement = "Match.Error.Unstable";
    public const string MatchMasterPlanRequired = "Match.Error.MasterPlanRequired";
    public const string MatchInvalidMasterPlanChain = "Match.Error.InvalidMasterPlanChain";
    public const string MatchTurnExpired = "Match.Error.TurnExpired";
    public const string MatchStaleRevision = "Match.Error.Stale";
    public const string MatchUnavailable = "Match.Error.Unavailable";
    public const string MatchEmptyTower = "Match.Error.EmptyTower";
    public const string MatchPlacementAvailable = "Match.Error.PlacementAvailable";
    public const string MatchInvalidVoter = "Match.Error.InvalidVoter";
    public const string MatchInvalidVoteTarget = "Match.Error.InvalidVoteTarget";
    public const string MatchVoteCooldown = "Match.Error.VoteCooldown";
    public const string MatchTooFewPlayersToVote = "Match.Error.TooFewPlayersToVote";
    public const string MatchAlreadyVoted = "Match.Error.AlreadyVoted";
    public const string MatchStaleVote = "Match.Error.StaleVote";
    public const string MatchSpecialActionUnavailable = "Match.Error.SpecialActionUnavailable";
    public const string MatchRecycleLimitReached = "Match.Error.RecycleLimitReached";
    public const string MatchRecycleDeckEmpty = "Match.Error.RecycleDeckEmpty";
    public const string MatchRecycleModuleNotBlocked = "Match.Error.RecycleModuleNotBlocked";
    public const string MatchInversionUnavailable = "Match.Error.InversionUnavailable";
    public const string MatchInvalidInversion = "Match.Error.InvalidInversion";

    public const string AccessVerificationRequired = "Access.Verification.Required";
}

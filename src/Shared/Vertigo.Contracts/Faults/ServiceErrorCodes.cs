namespace Vertigo.Contracts.Faults;

public static class ServiceErrorCodes
{
    public const string InvalidData = "INVALID_DATA";
    public const string DependencyUnavailable = "DEPENDENCY_UNAVAILABLE";
    public const string UnexpectedError = "UNEXPECTED_ERROR";
    public const string Unauthorized = "UNAUTHORIZED";
    public const string DirectoryPagingRequired = "DIRECTORY_PAGING_REQUIRED";

    public const string UsernameAlreadyRegistered = "USERNAME_ALREADY_REGISTERED";
    public const string EmailAlreadyRegistered = "EMAIL_ALREADY_REGISTERED";
    public const string InvalidRegistrationData = "INVALID_REGISTRATION_DATA";
    public const string InvalidCredentials = "INVALID_CREDENTIALS";
    public const string AccessVerificationRequired = "ACCESS_VERIFICATION_REQUIRED";
    public const string UserNotFound = "USER_NOT_FOUND";

    public const string FriendRequestAlreadySent = "FRIEND_REQUEST_ALREADY_SENT";
    public const string AlreadyFriends = "ALREADY_FRIENDS";
    public const string FriendshipBlocked = "FRIENDSHIP_BLOCKED";
    public const string FriendRequestNotFound = "FRIEND_REQUEST_NOT_FOUND";

    public const string LobbyNotFound = "LOBBY_NOT_FOUND";
    public const string LobbyFull = "LOBBY_FULL";
    public const string LobbyRegisteredHostRequired = "LOBBY_REGISTERED_HOST_REQUIRED";
    public const string LobbyAlreadyStarted = "LOBBY_ALREADY_STARTED";
    public const string LobbyCodeUnavailable = "LOBBY_CODE_UNAVAILABLE";
    public const string InvalidLobbyCapacity = "INVALID_LOBBY_CAPACITY";
    public const string LobbyEntryNotAllowed = "LOBBY_ENTRY_NOT_ALLOWED";
    public const string LobbyInviteNotAllowed = "LOBBY_INVITE_NOT_ALLOWED";
    public const string PlayerAlreadyInLobby = "PLAYER_ALREADY_IN_LOBBY";
    public const string LobbyNotMember = "LOBBY_NOT_MEMBER";
    public const string LobbyNotHost = "LOBBY_NOT_HOST";
    public const string LobbyNotReady = "LOBBY_NOT_READY";
    public const string LobbyAlreadyInGame = "LOBBY_ALREADY_IN_GAME";

    public const string ChatLanguageBlocked = "CHAT_LANGUAGE_BLOCKED";
    public const string LobbyChatNotAllowed = "LOBBY_CHAT_NOT_ALLOWED";

    public const string MatchNotActive = "MATCH_NOT_ACTIVE";
    public const string MatchNotYourTurn = "MATCH_NOT_YOUR_TURN";
    public const string MatchCardNotOwned = "MATCH_CARD_NOT_OWNED";
    public const string MatchInvalidPile = "MATCH_INVALID_PILE";
    public const string MatchUnstablePlacement = "MATCH_UNSTABLE_PLACEMENT";
    public const string MatchMasterPlanRequired = "MATCH_MASTER_PLAN_REQUIRED";
    public const string MatchInvalidMasterPlanChain = "MATCH_INVALID_MASTER_PLAN_CHAIN";
    public const string MatchTurnExpired = "MATCH_TURN_EXPIRED";
    public const string MatchStaleRevision = "MATCH_STALE_REVISION";
    public const string MatchUnavailable = "MATCH_UNAVAILABLE";
    public const string MatchEmptyTower = "MATCH_EMPTY_TOWER";
    public const string MatchPlacementAvailable = "MATCH_PLACEMENT_AVAILABLE";
    public const string MatchInvalidVoter = "MATCH_INVALID_VOTER";
    public const string MatchInvalidVoteTarget = "MATCH_INVALID_VOTE_TARGET";
    public const string MatchVoteCooldown = "MATCH_VOTE_COOLDOWN";
    public const string MatchTooFewPlayersToVote = "MATCH_TOO_FEW_PLAYERS_TO_VOTE";
    public const string MatchAlreadyVoted = "MATCH_ALREADY_VOTED";
    public const string MatchStaleVote = "MATCH_STALE_VOTE";
    public const string MatchSpecialActionUnavailable = "MATCH_SPECIAL_ACTION_UNAVAILABLE";
    public const string MatchRecycleLimitReached = "MATCH_RECYCLE_LIMIT_REACHED";
    public const string MatchRecycleDeckEmpty = "MATCH_RECYCLE_DECK_EMPTY";
    public const string MatchRecycleModuleNotBlocked = "MATCH_RECYCLE_MODULE_NOT_BLOCKED";
    public const string MatchInversionUnavailable = "MATCH_INVERSION_UNAVAILABLE";
    public const string MatchInvalidInversion = "MATCH_INVALID_INVERSION";
}

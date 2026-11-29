namespace Vertigo.Contracts.Endpoints;

public static class ServiceEndpoints
{
    public const string ServerIdentity = "vertigo-server";
    public const int TcpPort = 8081;

    public const string AccountServicePath = "/AccountService";
    public const string AuthServicePath = "/AuthService";
    public const string FriendshipServicePath = "/FriendshipService";
    public const string FriendshipNotificationServicePath = "/FriendshipNotificationService";
    public const string LobbyInvitationServicePath = "/LobbyInvitationService";
    public const string BlockedPlayerServicePath = "/BlockedPlayerService";
    public const string ChatServicePath = "/ChatService";
    public const string LobbyServicePath = "/LobbyService";
    public const string StatisticsServicePath = "/StatisticsService";

    public static bool IsServicePath(string? path)
    {
        return path is AccountServicePath or
            AuthServicePath or
            FriendshipServicePath or
            FriendshipNotificationServicePath or
            LobbyInvitationServicePath or
            BlockedPlayerServicePath or
            ChatServicePath or
            LobbyServicePath or
            StatisticsServicePath;
    }
}

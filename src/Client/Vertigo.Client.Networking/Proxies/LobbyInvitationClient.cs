using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class LobbyInvitationClient : ILobbyInvitationClient
{
    private readonly IServiceCaller _serviceCaller;

    public LobbyInvitationClient(IServiceCaller serviceCaller)
    {
        _serviceCaller = serviceCaller;
    }

    public ClientResult<DirectoryPage<FriendEntry, PlayerDirectoryCursor>> GetInvitableFriendsPage(
        DirectoryPageRequest<PlayerDirectoryCursor> request, string lobbyCode, string sessionToken)
    {
        return _serviceCaller.CallForSession<ILobbyInvitationService,
            (DirectoryPageRequest<PlayerDirectoryCursor> Request, string LobbyCode, string SessionToken),
            DirectoryPage<FriendEntry, PlayerDirectoryCursor>>(ServiceEndpoints.LobbyInvitationServicePath,
            (channel, args) => channel.GetInvitableFriendsPage(args.Request, args.LobbyCode, args.SessionToken),
            ((request, lobbyCode, sessionToken), sessionToken));
    }

    public ClientResult<DirectoryPage<LobbyInvitationEntry, LobbyInvitationCursor>> GetPendingLobbyInvitationsPage(
        DirectoryPageRequest<LobbyInvitationCursor> request, string sessionToken)
    {
        return _serviceCaller.CallForSession<ILobbyInvitationService,
            (DirectoryPageRequest<LobbyInvitationCursor>, string),
            DirectoryPage<LobbyInvitationEntry, LobbyInvitationCursor>>(ServiceEndpoints.LobbyInvitationServicePath,
            (channel, args) => channel.GetPendingLobbyInvitationsPage(args.Item1, args.Item2),
            ((request, sessionToken), sessionToken));
    }

    public ClientResult<List<FriendEntry>> GetInvitableFriends(string lobbyCode, string sessionToken)
    {
        return _serviceCaller.CallForSession<ILobbyInvitationService, (string, string), List<FriendEntry>>(
            ServiceEndpoints.LobbyInvitationServicePath,
            (channel, args) => channel.GetInvitableFriends(args.Item1, args.Item2),
            ((lobbyCode, sessionToken), sessionToken));
    }

    public ClientResult<List<Guid>> SendLobbyInvitations(string lobbyCode, List<Guid> targetIds, string sessionToken)
    {
        return _serviceCaller.CallForSession<ILobbyInvitationService, (string, List<Guid>, string), List<Guid>>(
            ServiceEndpoints.LobbyInvitationServicePath,
            (channel, args) => channel.SendLobbyInvitations(args.Item1, args.Item2, args.Item3),
            ((lobbyCode, targetIds, sessionToken), sessionToken));
    }

    public ClientResult<List<LobbyInvitationEntry>> GetPendingLobbyInvitations(string sessionToken)
    {
        return _serviceCaller.CallForSession<ILobbyInvitationService, string, List<LobbyInvitationEntry>>(
            ServiceEndpoints.LobbyInvitationServicePath,
            (channel, token) => channel.GetPendingLobbyInvitations(token),
            (sessionToken, sessionToken));
    }

    public ClientResult<bool> DeclineLobbyInvitation(string lobbyCode, string sessionToken)
    {
        return _serviceCaller.CallForSession<ILobbyInvitationService, (string, string), bool>(
            ServiceEndpoints.LobbyInvitationServicePath,
            (channel, args) => channel.DeclineLobbyInvitation(args.Item1, args.Item2),
            ((lobbyCode, sessionToken), sessionToken));
    }
}

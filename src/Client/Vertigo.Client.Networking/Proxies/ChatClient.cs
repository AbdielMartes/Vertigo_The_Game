using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class ChatClient : IChatClient
{
    private readonly IServiceCaller _serviceCaller;

    public ChatClient(IServiceCaller serviceCaller)
    {
        _serviceCaller = serviceCaller;
    }

    public ClientResult<bool> SendMatchMessage(MatchChatRequest request)
    {
        return _serviceCaller.CallForSession<IChatService, MatchChatRequest, bool>(
            ServiceEndpoints.ChatServicePath,
            (channel, message) => channel.SendMatchMessage(message),
            (request, request.SessionToken));
    }

    public ClientResult<bool> SendMessage(string lobbyCode, string text, string sessionToken)
    {
        return _serviceCaller.CallForSession<IChatService, (string, string, string), bool>(
            ServiceEndpoints.ChatServicePath,
            (channel, args) => channel.SendMessage(args.Item1, args.Item2, args.Item3),
            ((lobbyCode, text, sessionToken), sessionToken));
    }
}

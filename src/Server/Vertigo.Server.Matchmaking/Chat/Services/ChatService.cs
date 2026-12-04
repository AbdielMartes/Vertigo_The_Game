using CoreWCF;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Internal;
using Vertigo.Contracts.Models;
using Vertigo.Server.PlayerManagement.Authentication.Models;

namespace Vertigo.Server.Matchmaking.Chat.Services;

[ServiceBehavior(InstanceContextMode = InstanceContextMode.PerCall, ConcurrencyMode = ConcurrencyMode.Single)]
public sealed class ChatService : IChatService
{
    private readonly ILobbyDirectory _lobbies;
    private readonly ChatServiceDependencies _dependencies;

    public ChatService(ILobbyDirectory lobbies, ChatServiceDependencies dependencies)
    {
        ArgumentNullException.ThrowIfNull(lobbies);
        ArgumentNullException.ThrowIfNull(dependencies);
        _lobbies = lobbies;
        _dependencies = dependencies;
    }

    public bool SendMessage(string lobbyCode, string text, string sessionToken)
    {
        SessionIdentity sender = _dependencies.Sessions.Require(sessionToken, nameof(SendMessage));
        if (!LobbyCodeRules.TryNormalize(lobbyCode, out string code))
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        return Publish(sender, (code, RequireValidText(text), null));
    }

    public bool SendMatchMessage(MatchChatRequest request)
    {
        if (request is null)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        SessionIdentity sender = _dependencies.Sessions.Require(request.SessionToken, nameof(SendMatchMessage));
        if (request.MatchId == Guid.Empty || !LobbyCodeRules.TryNormalize(request.LobbyCode, out string code))
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, ServiceMessageKeys.InvalidData);
        }

        return Publish(sender, (code, RequireValidText(request.Text), request.MatchId));
    }

    private bool Publish(SessionIdentity sender, (string LobbyCode, string Text, Guid? MatchId) content)
    {
        if (_dependencies.LanguageFilter.ContainsBlockedLanguage(content.Text))
        {
            throw CreateFault(ServiceErrorCodes.ChatLanguageBlocked, ServiceMessageKeys.ChatLanguageBlocked);
        }

        LobbyChatMessage message = new()
        {
            LobbyCode = content.LobbyCode,
            MatchId = content.MatchId,
            SenderId = sender.PlayerId,
            SenderUsername = sender.Username,
            Text = content.Text,
            SentAt = _dependencies.TimeProvider.GetUtcNow().UtcDateTime
        };

        if (!_lobbies.PublishChatMessage(message))
        {
            throw CreateFault(ServiceErrorCodes.LobbyChatNotAllowed, ServiceMessageKeys.LobbyChatNotAllowed);
        }

        return true;
    }

    private static string RequireValidText(string? text)
    {
        ChatValidation validation = MatchChatRules.Validate(text);
        if (!validation.IsValid)
        {
            throw CreateFault(ServiceErrorCodes.InvalidData, validation.MessageKey);
        }

        return validation.Text;
    }

    private static FaultException<ServiceFault> CreateFault(string code, string key)
    {
        ServiceFault fault = new ServiceFault { ErrorCode = code, MessageKey = key };
        return new FaultException<ServiceFault>(fault, new FaultReason(code));
    }
}

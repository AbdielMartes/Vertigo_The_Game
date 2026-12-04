using System.ServiceModel;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Contracts.Callbacks;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Callbacks;

[CallbackBehavior(ConcurrencyMode = ConcurrencyMode.Single, UseSynchronizationContext = false)]
public sealed class LobbyCallbackHandler(long? sessionGeneration = null) : ILobbyCallback
{

    public event EventHandler<LobbyMember>? PlayerJoined;

    public event EventHandler<Guid>? PlayerLeft;

    public event EventHandler<LobbyChatMessage>? MessageReceived;

    public event EventHandler<LobbyPreparation>? PreparationChanged;

    public event EventHandler<MatchBoardChanged>? MatchBoardUpdated;

    public event EventHandler? StateInvalidated;
    public long? SessionGeneration { get; } = sessionGeneration;

    void ILobbyCallback.Notify(LobbyNotification notification)
    {
        switch (notification)
        {
            case { Kind: LobbyNotificationKind.PlayerJoined, JoinedPlayer: { } player,
                LeftPlayerId: null, ChatMessage: null, Preparation: null, BoardChange: null }
                when player.PlayerId != Guid.Empty && !string.IsNullOrWhiteSpace(player.Username):
                PlayerJoined?.Invoke(this, player);
                break;

            case { Kind: LobbyNotificationKind.PlayerLeft, LeftPlayerId: Guid playerId,
                JoinedPlayer: null, ChatMessage: null, Preparation: null, BoardChange: null }
                when playerId != Guid.Empty:
                PlayerLeft?.Invoke(this, playerId);
                break;

            case { Kind: LobbyNotificationKind.MessageReceived, ChatMessage: { } message,
                JoinedPlayer: null, LeftPlayerId: null, Preparation: null, BoardChange: null }
                when IsValidChat(message):
                MessageReceived?.Invoke(this, message);
                break;

            case { Kind: LobbyNotificationKind.PreparationChanged, Preparation: { } preparation,
                JoinedPlayer: null, LeftPlayerId: null, ChatMessage: null, BoardChange: null }
                when LobbyPreparationRules.IsValid(preparation):
                PreparationChanged?.Invoke(this, preparation);
                break;

            case { Kind: LobbyNotificationKind.MatchBoardUpdated, BoardChange: { } change,
                JoinedPlayer: null, LeftPlayerId: null, ChatMessage: null, Preparation: null }
                when IsValidBoardChange(change):
                MatchBoardUpdated?.Invoke(this, change);
                break;
            case null:
            case { Kind: LobbyNotificationKind.PreparationChanged or LobbyNotificationKind.MatchBoardUpdated }:
                ClientDiagnostics.Log.CallbackDiscarded(nameof(ILobbyCallback));
                StateInvalidated?.Invoke(this, EventArgs.Empty);
                break;
            default:
                ClientDiagnostics.Log.CallbackDiscarded(nameof(ILobbyCallback));
                break;
        }
    }

    private static bool IsValidChat(LobbyChatMessage message)
    {
        return LobbyCodeRules.TryNormalize(message.LobbyCode, out _)
            && message.SenderId != Guid.Empty
            && !string.IsNullOrWhiteSpace(message.SenderUsername)
            && message.MatchId != Guid.Empty
            && message.Sequence >= 0
            && MatchChatRules.CanSend(message.Text);
    }

    private static bool IsValidBoardChange(MatchBoardChanged change)
    {
        return LobbyCodeRules.TryNormalize(change.LobbyCode, out _)
            && change.MatchId != Guid.Empty
            && change.Revision > 0
            && change.PlayerUsername is not null
            && Enum.IsDefined(change.ActionKind)
            && (change.ActionKind != MatchBoardActionKind.Recycled
                || (change.CardNumber == 0 && change.PilePosition == 0));
    }
}

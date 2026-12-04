using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Diagnostics;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.Networking.Transport;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class MatchViewModel
{
    private readonly ChatTimeline _chatTimeline = new();
    private const string ChatSendFailed = "Lobby.MessageFailed";

    private readonly IChatClient? _chatClient;
    private string _draftMessage = string.Empty;
    private string _chatErrorMessage = string.Empty;
    private ChatValidation _draftValidation = MatchChatRules.Validate(null);
    private bool _isSendingChat;
    private long _draftRevision;

    public IAsyncRelayCommand SendChatCommand { get; }
    public ObservableCollection<MatchChatRow> ChatMessages => _chatTimeline.Rows;

    public string DraftMessage
    {
        get => _draftMessage;
        set
        {
            if (SetProperty(ref _draftMessage, value ?? string.Empty))
            {
                _draftRevision++;
                _draftValidation = MatchChatRules.Validate(_draftMessage);
                ChatErrorMessage = string.Empty;
                RefreshChatComposer();
            }
        }
    }

    public string ChatLengthLabel => ChatComposerText.Counter(_draftValidation);
    public string ChatStatus => ChatComposerText.Status(_text, _draftValidation, (_isSendingChat, ChatErrorMessage));
    public bool HasChatStatus => !string.IsNullOrEmpty(ChatStatus);

    public string ChatErrorMessage
    {
        get => _chatErrorMessage;
        private set
        {
            if (SetProperty(ref _chatErrorMessage, value))
            {
                OnPropertyChanged(nameof(ChatStatus));
                OnPropertyChanged(nameof(HasChatStatus));
            }
        }
    }

    private bool CanSendChat()
    {
        return _chatClient is not null && !NeedsReconnect && !MatchUnavailable && !_isLeavingMatch
            && !IsExitConfirmationOpen && !_isSendingChat && _draftValidation.IsValid
            && _session?.Generation is { } session
            && _turn is { EndReason: MatchEndReason.None, DeadlineUtc: not null }
            && _voting.Players.Exists(player => player.PlayerId == (_session?.GetPlayerId(session) ?? Guid.Empty));
    }

    private async Task SendChatAsync()
    {
        PlayerSession? playerSession = _session;
        long? session = playerSession?.Generation;
        if (playerSession is null || session is null || _chatClient is null
            || !CanSendChat() || _guard?.HasActiveSession() != true)
        {
            return;
        }

        BoardRequestIdentity identity = new(session.Value, _matchId, _generation);
        MatchChatRequest request = new()
        {
            LobbyCode = _lobbyCode, MatchId = _matchId, Text = _draftValidation.Text
        };
        long revision = _draftRevision;
        _isSendingChat = true;
        ChatErrorMessage = string.Empty;
        RefreshChatComposer();
        ClientResult<bool> result;
        try
        {
            result = await Task.Run(() => playerSession.RunWithToken(session, token =>
            {
                request.SessionToken = token;
                return _chatClient.SendMatchMessage(request);
            }));
        }
        catch (Exception ex)
        {
            ClientDiagnostics.Log.UnexpectedFailure(nameof(SendChatAsync), ex.GetType().Name, ex.HResult);
            result = ClientResult<bool>.TechnicalFailure(CommunicationFailureClassifier.Classify(ex));
        }

        await Dispatcher.UIThread.InvokeAsync(() => ApplyChatSendResult(identity, revision, result));
    }

    private void ApplyChatSendResult(BoardRequestIdentity identity, long sentRevision, ClientResult<bool> result)
    {
        if (!IsCurrent(identity.Session, identity.MatchId, identity.Generation))
        {
            return;
        }

        _isSendingChat = false;
        if (_errors?.IsUnauthorized(result) == true)
        {
            _guard?.Invalidate(identity.Session);
        }
        else
        {
            bool blocked = result.ErrorCode == ServiceErrorCodes.ChatLanguageBlocked;
            if (blocked)
            {
                string username = _session?.GetUsername(identity.Session) ?? string.Empty;
                _chatTimeline.Add(MatchChatRow.Blocked(username, _text.Get("Chat.ExplicitContent")));
            }

            if (!result.IsSuccess || !result.Value)
            {
                ChatErrorMessage = result.ErrorCode == ServiceErrorCodes.LobbyChatNotAllowed
                    ? _text.Get("Chat.MatchUnavailable")
                    : _errors?.FromResult(result, ChatSendFailed) ?? _text.Get(ChatSendFailed);
            }
            else if (_draftRevision == sentRevision)
            {
                DraftMessage = string.Empty;
            }
        }
        RefreshChatComposer();
    }

    private void OnMatchChatReceived(object? sender, LobbyChatMessage message)
    {
        long? session = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _session?.Generation;
        int generation = _generation;
        Dispatcher.UIThread.Post(() =>
        {
            if (generation == _generation)
            {
                ApplyChatNotification(session, message);
            }
        });
    }

    internal void ApplyChatNotification(long? generation, LobbyChatMessage message)
    {
        if (generation is long origin && _session?.IsCurrent(origin) == true)
        {
            ApplyChatMessage(message);
        }
    }

    internal void ApplyChatMessage(LobbyChatMessage message)
    {
        if (_matchId == Guid.Empty || message.MatchId != _matchId
            || !string.Equals(message.LobbyCode, _lobbyCode, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _chatTimeline.Receive(message);
    }

    private void RefreshChatComposer()
    {
        OnPropertyChanged(nameof(ChatLengthLabel));
        OnPropertyChanged(nameof(ChatStatus));
        OnPropertyChanged(nameof(HasChatStatus));
        SendChatCommand.NotifyCanExecuteChanged();
    }

    private void ResetChat()
    {
        _isSendingChat = false;
        _chatTimeline.Clear();
        _draftValidation = MatchChatRules.Validate(null);
        DraftMessage = string.Empty;
        ChatErrorMessage = string.Empty;
        RefreshChatComposer();
    }
}

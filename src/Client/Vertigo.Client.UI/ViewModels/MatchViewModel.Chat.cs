using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.ViewModels.Presentation;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class MatchViewModel
{
    private const int MaximumRetainedChatMessages = 100;
    private const string ChatSendFailed = "Lobby.MessageFailed";

    private readonly IChatClient? _chatClient;
    private string _draftMessage = string.Empty;
    private string _chatErrorMessage = string.Empty;

    public IAsyncRelayCommand SendChatCommand { get; }
    public ObservableCollection<MatchChatRow> ChatMessages { get; } = new();

    public string DraftMessage
    {
        get => _draftMessage;
        set
        {
            if (SetProperty(ref _draftMessage, value ?? string.Empty))
            {
                OnPropertyChanged(nameof(ChatLengthLabel));
                SendChatCommand.NotifyCanExecuteChanged();
            }
        }
    }

    public string ChatLengthLabel => $"{DraftMessage.Length}/{MatchChatRules.MaximumLength}";

    public string ChatErrorMessage
    {
        get => _chatErrorMessage;
        private set
        {
            if (SetProperty(ref _chatErrorMessage, value))
            {
                OnPropertyChanged(nameof(HasChatError));
            }
        }
    }

    public bool HasChatError => !string.IsNullOrEmpty(ChatErrorMessage);

    private bool CanSendChat()
    {
        return _chatClient is not null && !NeedsReconnect && !MatchUnavailable && !_isLeavingMatch
            && !IsExitConfirmationOpen && MatchChatRules.CanSend(DraftMessage)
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
            LobbyCode = _lobbyCode, MatchId = _matchId, Text = DraftMessage
        };
        ChatErrorMessage = string.Empty;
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
            Debug.WriteLine($"Match chat send failed: {ex.GetType().Name}.");
            result = ClientResult<bool>.TechnicalFailure(FailureKind.Unexpected);
        }

        await Dispatcher.UIThread.InvokeAsync(() => ApplyChatSendResult(identity, request.Text, result));
    }

    private void ApplyChatSendResult(BoardRequestIdentity identity, string sentText, ClientResult<bool> result)
    {
        if (!IsCurrent(identity.Session, identity.MatchId, identity.Generation))
        {
            return;
        }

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
                AddChatRow(MatchChatRow.Blocked(username, _text.Get("Chat.ExplicitContent")));
            }

            if (blocked || (result.IsSuccess && result.Value))
            {
                if (DraftMessage == sentText)
                {
                    DraftMessage = string.Empty;
                }
            }
            else
            {
                ChatErrorMessage = _errors?.FromResult(result, ChatSendFailed) ?? _text.Get(ChatSendFailed);
            }
        }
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

        AddChatRow(MatchChatRow.FromMessage(message));
    }

    private void AddChatRow(MatchChatRow row)
    {
        ChatMessages.Add(row);
        if (ChatMessages.Count > MaximumRetainedChatMessages)
        {
            ChatMessages.RemoveAt(0);
        }
    }
}

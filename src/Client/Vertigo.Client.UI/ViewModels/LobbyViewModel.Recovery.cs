using System;
using System.Collections.Generic;
using System.ServiceModel;
using System.Threading.Tasks;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Core.Navigation;
using Vertigo.Client.Networking.Callbacks;
using Vertigo.Client.Networking.Transport;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels;

public sealed partial class LobbyViewModel
{
    private readonly HashSet<Guid> _disconnectedPlayers = new();
    private bool _isRecoveryRequired;
    private long _channelRevision;

    public IAsyncRelayCommand RecoverLobbyCommand { get; }
    public string RecoverLobbyText => _text.Get("Community.Retry");

    public bool IsRecoveryRequired
    {
        get
        {
            return _isRecoveryRequired;
        }
        private set
        {
            if (SetProperty(ref _isRecoveryRequired, value))
            {
                OnPropertyChanged(nameof(CanPrepare));
                OnPropertyChanged(nameof(CanStart));
                SendMessageCommand.NotifyCanExecuteChanged();
                UpdateInviteRoom();
            }
        }
    }

    private void HandleLobbyConnectionLost(object? sender, EventArgs args)
    {
        long? session = (sender as LobbyCallbackHandler)?.SessionGeneration ?? _playerSession.Generation;
        long generation = _lobbyGeneration;
        long channel = _channelRevision;
        Dispatcher.UIThread.Post(() =>
        {
            if (session is long active && channel == _channelRevision && IsCurrentWaitingLobby(active, generation))
            {
                IsRecoveryRequired = true;
                ErrorMessage = _text.Get("Lobby.ConnectionLost");
            }
        });
    }

    private bool IsCurrentWaitingLobby(long session, long generation)
    {
        return !_disposed && generation == _lobbyGeneration && IsCurrentSession(session)
            && _navigation.CurrentPage == NavigationPage.Lobby && !IsMatchStarted && LobbyCode.Length > 0;
    }

    private async Task RecoverLobbyAsync()
    {
        if (!IsRecoveryRequired || IsBusy || _playerSession.Generation is not long session)
        {
            return;
        }

        IsBusy = true;
        long generation = _lobbyGeneration;
        string code = LobbyCode;
        try
        {
            LobbyAdmission admission = await Task.Run(() => _playerSession.RunWithToken(session,
                token => _lobbyClient.RecoverLobby(code, token)));
            if (IsCurrentWaitingLobby(session, generation))
            {
                ApplyRecoveredAdmission(admission, session);
                if (await RefreshPreparationAsync(session) && generation == _lobbyGeneration)
                {
                    IsRecoveryRequired = false;
                    ErrorMessage = string.Empty;
                }
            }
        }
        catch (Exception ex)
        {
            if (IsCurrentWaitingLobby(session, generation))
            {
                HandleRecoveryFailure(ex, session);
            }
        }
        finally
        {
            if (generation == _lobbyGeneration)
            {
                EndOperation(session);
            }
        }
    }

    private void ApplyRecoveredAdmission(LobbyAdmission admission, long session)
    {
        Members.Clear();
        foreach (LobbyMember member in admission.ExistingMembers)
        {
            Members.Add(member);
        }

        AddLocalMember(session);
        HostPlayerId = admission.HostPlayerId;
        SetRoomDetails(admission.IsPublic, admission.MaxPlayers);
        _channelRevision++;
        _lobbyClient.ReplayPendingEvents();
    }

    private void HandleRecoveryFailure(Exception exception, long session)
    {
        if (exception is FaultException<ServiceFault> { Detail.ErrorCode: ServiceErrorCodes.LobbyNotFound
            or ServiceErrorCodes.LobbyNotMember })
        {
            ReturnFromClosedRoom("Lobby.RecoveryUnavailable");
        }
        else
        {
            HandleServiceFailure(exception, session, "Lobby.ConnectionLost");
        }
    }

    private async Task RecoverMutationOutcomeAsync(Exception exception, long session, string message)
    {
        HandleServiceFailure(exception, session, message);
        bool isAlreadyInGame = exception is FaultException<ServiceFault>
            { Detail.ErrorCode: ServiceErrorCodes.LobbyAlreadyInGame };
        if ((isAlreadyInGame || CommunicationFailureClassifier.HasUnconfirmedOutcome(exception))
            && IsCurrentSession(session))
        {
            await RefreshPreparationAsync(session);
        }
    }
    private async Task RecoverLeaveOutcomeAsync(Exception exception, (long Session, long Generation, string Code) room)
    {
        HandleServiceFailure(exception, room.Session, "Lobby.LeaveFailed");
        if (!CommunicationFailureClassifier.HasUnconfirmedOutcome(exception) || !IsCurrentSession(room.Session))
        {
            return;
        }

        try
        {
            LobbyPreparation? preparation = await Task.Run(() => _playerSession.RunWithToken(room.Session,
                token => _lobbyClient.GetCurrentLobby(token)));
            bool hasLeft = !string.Equals(room.Code, preparation?.LobbyCode, StringComparison.OrdinalIgnoreCase);
            ApplyLeaveResult(hasLeft, room.Session, room.Generation);
        }
        catch (Exception ex)
        {
            if (room.Generation == _lobbyGeneration)
            {
                HandleServiceFailure(ex, room.Session, "Lobby.LeaveFailed");
            }
        }
    }
}

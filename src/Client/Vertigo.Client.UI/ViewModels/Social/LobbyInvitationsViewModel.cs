using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.UI.ViewModels.Dependencies;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed class LobbyInvitationsViewModel : SocialViewModelBase
{
    private readonly ILobbyInvitationClient _client;
    private readonly LobbyViewModel _lobby;
    private string _declinedCode = string.Empty;
    private string _acceptedCode = string.Empty;

    public LobbyInvitationsViewModel(ILobbyInvitationClient client, SocialOperation operation,
        LobbyInvitationContext context) : base(operation, context.Text)
    {
        _client = client;
        _lobby = context.Lobby;
        InvitationsPage = new(new(
            page => _client.GetPendingLobbyInvitationsPage(
                DirectoryPageItems.Request(page.Cursor), page.Token),
            entry => entry.SenderId != Guid.Empty
                && (string.IsNullOrEmpty(entry.SenderUsername)
                    || DirectoryPageItems.Player(entry.SenderUsername, entry.SenderId) is not null)
                ? DirectoryPageItems.Lobby(entry.LobbyCode, entry.CurrentPlayers, entry.MaxPlayers) : null,
            (cursor, entry, _) => cursor.LobbyCode == entry.LobbyCode), operation, "Social.InvitationFailed");
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        DeclineCommand = new AsyncRelayCommand(DeclineAsync);
        AcceptCommand = new AsyncRelayCommand(AcceptAsync);
    }

    public PagedDirectory<LobbyInvitationEntry, LobbyInvitationCursor> InvitationsPage { get; }

    public ObservableCollection<LobbyInvitationEntry> PendingInvitations => InvitationsPage.Items;
    public string DeclinedCode { get => _declinedCode; set => SetProperty(ref _declinedCode, value); }
    public string AcceptedCode { get => _acceptedCode; set => SetProperty(ref _acceptedCode, value); }
    public IAsyncRelayCommand RefreshCommand { get; }
    public IAsyncRelayCommand DeclineCommand { get; }
    public IAsyncRelayCommand AcceptCommand { get; }

    public Task RefreshAsync()
    {
        return Operation.GetRegisteredGeneration() is { } session
            ? InvitationsPage.RefreshAsync(session) : Task.CompletedTask;
    }

    // Joining the lobby is the server-side acceptance of an invitation.
    // The server checks the invitation, room capacity and session before admitting the player.
    public async Task<bool> AcceptInvitationAsync(string code)
    {
        bool accepted = false;
        long? session = null;
        string normalizedCode = code?.Trim() ?? string.Empty;

        if (!IsBusy && !string.IsNullOrWhiteSpace(normalizedCode))
        {
            session = Operation.GetRegisteredGeneration();
            if (session is long active)
            {
                bool isPending = PendingInvitations.Any(invitation =>
                    string.Equals(invitation.LobbyCode, normalizedCode, StringComparison.OrdinalIgnoreCase));

                if (!isPending)
                {
                    ErrorMessage = Text.Get("Social.InvitationUnavailable");
                }
                else
                {
                    IsBusy = true;
                    ClearError();
                    try
                    {
                        if (Operation.IsCurrent(active))
                        {
                            bool joined = await _lobby.JoinAsync(normalizedCode, active);
                            if (Operation.IsCurrent(active))
                            {
                                if (joined)
                                {
                                    LobbyInvitationEntry? acceptedInvitation = PendingInvitations.FirstOrDefault(invitation =>
                                        string.Equals(invitation.LobbyCode, normalizedCode, StringComparison.OrdinalIgnoreCase));
                                    if (acceptedInvitation is not null)
                                    {
                                        PendingInvitations.Remove(acceptedInvitation);
                                    }
                                    accepted = true;
                                }
                                else
                                {
                                    ErrorMessage = _lobby.ErrorMessage;
                                }
                            }
                        }
                    }
                    finally
                    {
                        CompleteOperation(active);
                    }
                }
            }
        }

        return accepted;
    }

    private async Task AcceptAsync()
    {
        await AcceptInvitationAsync(AcceptedCode);
    }

    private async Task DeclineAsync()
    {
        string code = DeclinedCode;
        if (!IsBusy && PendingInvitations.Any(entry => entry.LobbyCode == code)
            && Operation.GetRegisteredGeneration() is { } session)
        {
            IsBusy = true;
            try
            {
                ClientResult<bool> result = await Operation.RunAsync(session,
                    token => _client.DeclineLobbyInvitation(code, token));
                bool isCurrent = Operation.Check(result, session);
                if (isCurrent && (!result.IsSuccess || !result.Value))
                {
                    ErrorMessage = Operation.Error(result, "Social.InvitationFailed");
                }
                if (!isCurrent || !result.IsSuccess || !result.Value)
                {
                    return;
                }
            }
            catch (Exception)
            {
                if (Operation.IsCurrent(session))
                {
                    ErrorMessage = Text.Get("Social.InvitationFailed");
                }
            }
            finally
            {
                CompleteOperation(session);
            }
            if (Operation.IsCurrent(session))
            {
                await RefreshAsync();
            }
        }
    }

    public void Reset()
    {
        IsBusy = false;
        InvitationsPage.Reset();
        DeclinedCode = string.Empty;
        AcceptedCode = string.Empty;
        ClearError();
    }
}

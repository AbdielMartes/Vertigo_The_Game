using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.UI.ViewModels.Dependencies;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed partial class LobbyInvitationsViewModel : SocialViewModelBase
{
    private readonly ILobbyInvitationClient _client;
    private readonly LobbyViewModel _lobby;
    private string _declinedCode = string.Empty;
    private string _acceptedCode = string.Empty;
    private long _navigationRevision;

    public PagedDirectory<LobbyInvitationEntry, LobbyInvitationCursor> InvitationsPage { get; }
    public IAsyncRelayCommand RefreshCommand { get; }
    public IAsyncRelayCommand DeclineCommand { get; }
    public IAsyncRelayCommand AcceptCommand { get; }

    public ObservableCollection<LobbyInvitationEntry> PendingInvitations => InvitationsPage.Items;
    public string DeclinedCode
    {
        get
        {
            return _declinedCode;
        }
        set
        {
            SetProperty(ref _declinedCode, value);
        }
    }
    public string AcceptedCode
    {
        get
        {
            return _acceptedCode;
        }
        set
        {
            SetProperty(ref _acceptedCode, value);
        }
    }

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
        RefreshCommand = new AsyncRelayCommand(RetryAsync);
        DeclineCommand = new AsyncRelayCommand(DeclineAsync);
        AcceptCommand = new AsyncRelayCommand(AcceptAsync);
    }

    public Task RefreshAsync()
    {
        return Operation.GetRegisteredGeneration() is { } session
            ? InvitationsPage.RefreshAsync(session) : Task.CompletedTask;
    }

    public async Task<bool> AcceptInvitationAsync(string code)
    {
        string normalizedCode = code?.Trim() ?? string.Empty;
        if (IsBusy || string.IsNullOrWhiteSpace(normalizedCode)
            || Operation.GetRegisteredGeneration() is not long session)
        {
            return false;
        }

        if (!PendingInvitations.Any(invitation => MatchesCode(invitation, normalizedCode)))
        {
            ErrorMessage = Text.Get("Social.InvitationUnavailable");
            return false;
        }

        return await JoinInvitationAsync(normalizedCode, (session, _navigationRevision));
    }

    private async Task<bool> JoinInvitationAsync(string code, (long Session, long Revision) context)
    {
        IsBusy = true;
        ClearError();
        try
        {
            bool isJoined = await _lobby.JoinAsync(code, context.Session,
                () => context.Revision == _navigationRevision);
            if (context.Revision == _navigationRevision && Operation.IsCurrent(context.Session))
            {
                ApplyJoinResult(code, isJoined);
            }

            return isJoined && Operation.IsCurrent(context.Session);
        }
        finally
        {
            if (context.Revision == _navigationRevision)
            {
                CompleteOperation(context.Session);
            }
        }
    }

    private void ApplyJoinResult(string code, bool isJoined)
    {
        if (isJoined)
        {
            if (PendingInvitations.FirstOrDefault(invitation => MatchesCode(invitation, code)) is { } accepted)
            {
                PendingInvitations.Remove(accepted);
            }
        }
        else
        {
            ErrorMessage = _lobby.ErrorMessage;
        }
    }

    private static bool MatchesCode(LobbyInvitationEntry invitation, string code)
    {
        return string.Equals(invitation.LobbyCode, code, StringComparison.OrdinalIgnoreCase);
    }

    public void Reset()
    {
        _navigationRevision++;
        ResetMutation();
        InvitationsPage.Reset();
        DeclinedCode = string.Empty;
        AcceptedCode = string.Empty;
        ClearError();
    }

    private Task RetryAsync()
    {
        ClearError();
        return RefreshAsync();
    }

    private async Task AcceptAsync()
    {
        await AcceptInvitationAsync(AcceptedCode);
    }

    private Task DeclineAsync()
    {
        Task mutation;
        string code = DeclinedCode;
        if (!IsBusy && PendingInvitations.Any(entry => entry.LobbyCode == code)
            && Operation.GetRegisteredGeneration() is { } session)
        {
            mutation = RunMutationAndRefreshAsync(session, token => _client.DeclineLobbyInvitation(code, token),
                ("Social.InvitationFailed", RefreshAsync, null));
        }
        else
        {
            mutation = Task.CompletedTask;
        }

        return mutation;
    }
}

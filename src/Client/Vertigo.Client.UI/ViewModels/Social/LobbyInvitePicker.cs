using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed class LobbyInvitePicker : SocialViewModelBase
{
    private readonly ILobbyInvitationClient _client;
    private string _lobbyCode = string.Empty;
    private bool _isOpen;
    private FriendEntry? _selected;

    public LobbyInvitePicker(ILobbyInvitationClient client, SocialOperation operation, ITextLocalizer text)
        : base(operation, text)
    {
        _client = client;
        Page = new(new(
            input => _client.GetInvitableFriendsPage(DirectoryPageItems.Request(input.Cursor), input.Scope,
                input.Token),
            friend => DirectoryPageItems.Player(friend.Username, friend.PlayerId),
            (cursor, friend, room) => DirectoryPageItems.MatchesPlayer(cursor, PlayerDirectoryKind.InvitableFriends,
                (friend.Username, friend.PlayerId, room))), operation, "Social.InvitationFailed");
        Page.PreserveSelection(() => Selected, friend => Selected = friend);
        ToggleCommand = new AsyncRelayCommand(ToggleAsync);
        InviteCommand = new AsyncRelayCommand(InviteAsync, () => Selected is not null && !IsBusy);
    }

    public PagedDirectory<FriendEntry, PlayerDirectoryCursor> Page { get; }
    public IAsyncRelayCommand ToggleCommand { get; }
    public IAsyncRelayCommand InviteCommand { get; }
    public string OpenText => Text.Get("Lobby.InviteFriends");
    public string InviteText => Text.Get("Lobby.InvitePlayer");
    public string LoadMoreText => Text.Get("Directory.LoadMore");

    public bool CanInvite => _lobbyCode.Length > 0;

    public bool IsOpen
    {
        get => _isOpen;
        private set => SetProperty(ref _isOpen, value);
    }

    public FriendEntry? Selected
    {
        get => _selected;
        set
        {
            if (SetProperty(ref _selected, value))
            {
                InviteCommand.NotifyCanExecuteChanged();
            }
        }
    }

    internal void SetRoom(string? code)
    {
        string room = LobbyCodeRules.TryNormalize(code, out string normalized)
            && Operation.GetRegisteredGeneration() is not null ? normalized : string.Empty;
        if (room != _lobbyCode)
        {
            _lobbyCode = room;
            IsBusy = false;
            IsOpen = false;
            Selected = null;
            Page.Reset();
            ClearError();
            OnPropertyChanged(nameof(CanInvite));
        }

        OnPropertyChanged(nameof(OpenText));
        OnPropertyChanged(nameof(InviteText));
        OnPropertyChanged(nameof(LoadMoreText));
    }

    internal Task RefreshIfOpenAsync()
    {
        return IsOpen && Operation.GetRegisteredGeneration() is { } session
            ? Page.RefreshAsync(session, _lobbyCode) : Task.CompletedTask;
    }

    private Task ToggleAsync()
    {
        IsOpen = CanInvite && !IsOpen;
        if (!IsOpen)
        {
            Page.Reset();
            Selected = null;
        }

        return RefreshIfOpenAsync();
    }

    private async Task InviteAsync()
    {
        string room = _lobbyCode;
        if (!IsBusy && IsOpen && Selected is { } friend && Page.Items.Contains(friend)
            && Operation.GetRegisteredGeneration() is { } session)
        {
            IsBusy = true;
            try
            {
                var result = await Operation.RunAsync(session,
                    token => _client.SendLobbyInvitations(room, [friend.PlayerId], token));
                if (room == _lobbyCode && Operation.Check(result, session))
                {
                    ErrorMessage = result.IsSuccess && result.Value?.Contains(friend.PlayerId) == true
                        ? string.Empty : Operation.Error(result, "Social.InvitationFailed");
                    await RefreshIfOpenAsync();
                }
            }
            finally
            {
                CompleteOperation(session);
                InviteCommand.NotifyCanExecuteChanged();
            }
        }
    }
}

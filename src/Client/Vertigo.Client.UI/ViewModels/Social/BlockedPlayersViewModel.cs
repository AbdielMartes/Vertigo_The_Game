using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Input;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.Utilities.Localization.Interfaces;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed partial class BlockedPlayersViewModel : SocialViewModelBase
{
    private readonly IBlockedPlayerClient _client;
    private Guid _selectedPlayerId;

    public PagedDirectory<BlockedPlayerSummary, BlockedPlayersCursor> PlayersPage { get; }
    public IAsyncRelayCommand RefreshCommand { get; }
    public IAsyncRelayCommand BlockCommand { get; }
    public IAsyncRelayCommand UnblockCommand { get; }
    public ObservableCollection<BlockedPlayerSummary> BlockedPlayers => PlayersPage.Items;
    public Guid SelectedPlayerId
    {
        get
        {
            return _selectedPlayerId;
        }
        set
        {
            SetProperty(ref _selectedPlayerId, value);
        }
    }

    public BlockedPlayersViewModel(IBlockedPlayerClient client, SocialOperation operation, ITextLocalizer text)
        : base(operation, text)
    {
        _client = client;
        PlayersPage = new(new(
            page => _client.GetBlockedPlayersPage(new BlockedPlayersPageRequest { Cursor = page.Cursor },
                page.Token),
            player => DirectoryPageItems.Player(player.Username, player.PlayerId),
            (cursor, player, _) => cursor.Username == player.Username && cursor.PlayerId == player.PlayerId),
            operation, "Social.BlockFailed");
        RefreshCommand = new AsyncRelayCommand(RefreshAsync);
        BlockCommand = new AsyncRelayCommand(BlockAsync);
        UnblockCommand = new AsyncRelayCommand(UnblockAsync);
    }

    public Task RefreshAsync()
    {
        return Operation.GetRegisteredGeneration() is { } session
            ? PlayersPage.RefreshAsync(session) : Task.CompletedTask;
    }
    internal Task BlockPlayerAsync(Guid playerId, Action<string> report, Func<Task> refreshRelations)
    {
        return ChangeAsync(playerId, true, (report, refreshRelations));
    }

    public void Reset()
    {
        ResetMutation();
        SelectedPlayerId = Guid.Empty;
        PlayersPage.Reset();
        ClearError();
    }

    private Task BlockAsync()
    {
        return ChangeAsync(SelectedPlayerId, true);
    }
    private Task UnblockAsync()
    {
        return ChangeAsync(SelectedPlayerId, false);
    }

    private Task ChangeAsync(Guid playerId, bool block, (Action<string> Report, Func<Task> Refresh)? context = null)
    {
        bool hasTarget = block || BlockedPlayers.Any(row => row.PlayerId == playerId);
        if (IsBusy || playerId == Guid.Empty || !hasTarget || Operation.GetRegisteredGeneration() is not { } session)
        {
            return Task.CompletedTask;
        }

        return RunMutationAndRefreshAsync(session,
            token => block ? _client.BlockPlayer(playerId, token) : _client.UnblockPlayer(playerId, token),
            ("Social.BlockFailed", () => RefreshAfterChangeAsync(session, context?.Refresh), context?.Report));
    }

    private async Task RefreshAfterChangeAsync(long session, Func<Task>? refreshRelations)
    {
        await PlayersPage.RefreshAsync(session);
        if (refreshRelations is not null && Operation.IsCurrent(session))
        {
            await refreshRelations();
        }
    }
}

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
    internal Task BlockPlayerAsync(Guid playerId, Action<string> report)
    {
        return ChangeAsync(playerId, true, report);
    }

    public void Reset()
    {
        IsBusy = false;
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

    private async Task ChangeAsync(Guid playerId, bool block, Action<string>? report = null)
    {
        bool hasTarget = block || BlockedPlayers.Any(row => row.PlayerId == playerId);
        if (!IsBusy && playerId != Guid.Empty && hasTarget && Operation.GetRegisteredGeneration() is { } session)
        {
            report ??= message => ErrorMessage = message;
            report(string.Empty);
            IsBusy = true;
            try
            {
                ClientResult<bool> result = await Operation.RunAsync(session,
                    token => block ? _client.BlockPlayer(playerId, token) : _client.UnblockPlayer(playerId, token));
                if (!CanApplyBlockChange(result, session, report))
                {
                    return;
                }
            }
            catch (Exception ex)
            {
                SocialOperation.RecordUnexpected(ex, nameof(ChangeAsync));
                if (Operation.IsCurrent(session))
                {
                    report(Text.Get("Social.BlockFailed"));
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

    private bool CanApplyBlockChange(ClientResult<bool> result, long session, Action<string> report)
    {
        bool canApply = Operation.Check(result, session);
        if (canApply && (!result.IsSuccess || !result.Value))
        {
            report(Operation.Error(result, "Social.BlockFailed"));
            canApply = false;
        }

        return canApply;
    }
}

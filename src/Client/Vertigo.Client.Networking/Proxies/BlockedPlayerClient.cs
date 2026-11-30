using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Endpoints;
using Vertigo.Contracts.Interfaces;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.Networking.Proxies;

public sealed class BlockedPlayerClient : IBlockedPlayerClient
{
    private readonly IServiceCaller _serviceCaller;

    public BlockedPlayerClient(IServiceCaller serviceCaller)
    {
        _serviceCaller = serviceCaller;
    }

    public ClientResult<List<BlockedPlayerSummary>> GetBlockedPlayers(string sessionToken)
    {
        return _serviceCaller.CallForSession<IBlockedPlayerService, string, List<BlockedPlayerSummary>>(
            ServiceEndpoints.BlockedPlayerServicePath,
            (channel, token) => channel.GetBlockedPlayers(token),
            (sessionToken, sessionToken));
    }

    public ClientResult<DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor>> GetBlockedPlayersPage(
        BlockedPlayersPageRequest request, string sessionToken)
    {
        return _serviceCaller.CallForSession<IBlockedPlayerService, (BlockedPlayersPageRequest, string),
            DirectoryPage<BlockedPlayerSummary, BlockedPlayersCursor>>(
            ServiceEndpoints.BlockedPlayerServicePath,
            (channel, args) => channel.GetBlockedPlayersPage(args.Item1, args.Item2),
            ((request, sessionToken), sessionToken));
    }

    public ClientResult<bool> BlockPlayer(Guid otherPlayerId, string sessionToken)
    {
        return _serviceCaller.CallForSession<IBlockedPlayerService, (Guid, string), bool>(
            ServiceEndpoints.BlockedPlayerServicePath,
            (channel, args) => channel.BlockPlayer(args.Item1, args.Item2),
            ((otherPlayerId, sessionToken), sessionToken));
    }

    public ClientResult<bool> UnblockPlayer(Guid otherPlayerId, string sessionToken)
    {
        return _serviceCaller.CallForSession<IBlockedPlayerService, (Guid, string), bool>(
            ServiceEndpoints.BlockedPlayerServicePath,
            (channel, args) => channel.UnblockPlayer(args.Item1, args.Item2),
            ((otherPlayerId, sessionToken), sessionToken));
    }
}

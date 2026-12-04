using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Vertigo.Client.Networking.Interfaces;
using Vertigo.Client.Networking.Results;
using Vertigo.Client.UI.ViewModels.Utilities;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Social;

public sealed class PendingSocialNotifications(
    IFriendshipClient friends, ILobbyInvitationClient invitations, SocialOperation operation)
{
    internal Task<ClientResult<List<HomeNotification>>> ReadAsync(long generation)
    {
        return operation.RunAsync(generation, Read);
    }

    private ClientResult<List<HomeNotification>> Read(string token)
    {
        List<HomeNotification> pending = [];
        ClientResult<bool> result = ReadPages<FriendshipInvitationEntry, PlayerDirectoryCursor>(
            cursor => friends.GetPendingFriendRequestsPage(DirectoryPageItems.Request(cursor), token),
            static entry => DirectoryPageItems.Player(entry.SenderUsername, entry.SenderId),
            entry => pending.Add(new HomeNotification(false, entry.SenderUsername)));

        if (result.IsSuccess)
        {
            result = ReadPages<LobbyInvitationEntry, LobbyInvitationCursor>(
                cursor => invitations.GetPendingLobbyInvitationsPage(DirectoryPageItems.Request(cursor), token),
                static entry => DirectoryPageItems.Lobby(entry.LobbyCode, entry.CurrentPlayers, entry.MaxPlayers),
                entry => pending.Add(new HomeNotification(true, entry.SenderUsername, entry.LobbyCode)));
        }

        return result.IsSuccess
            ? ClientResult<List<HomeNotification>>.Success(pending)
            : ForwardFailure<bool, List<HomeNotification>>(result);
    }

    private static ClientResult<bool> ReadPages<TItem, TCursor>(
        Func<TCursor?, ClientResult<DirectoryPage<TItem, TCursor>>> read, Func<TItem, object?> key, Action<TItem> add)
        where TCursor : class
    {
        HashSet<object> seen = [];
        TCursor? cursor = null;
        ClientResult<bool> result;
        do
        {
            ClientResult<DirectoryPage<TItem, TCursor>> reply = read(cursor);
            cursor = null;
            if (!reply.IsSuccess)
            {
                result = ForwardFailure<DirectoryPage<TItem, TCursor>, bool>(reply);
            }
            else if (reply.Value is { Items: { Count: <= DirectoryPageLimits.MaximumSize } rows } page)
            {
                int previousCount = seen.Count;
                bool valid = true;
                foreach (TItem item in rows)
                {
                    if (item is null || key(item) is not { } itemKey)
                    {
                        valid = false;
                        break;
                    }

                    if (seen.Add(itemKey))
                    {
                        add(item);
                    }
                }

                bool canContinue = valid && (page.NextCursor is null || previousCount < seen.Count);
                result = canContinue ? ClientResult<bool>.Success(true) : InvalidPage();
                cursor = canContinue ? page.NextCursor : null;
            }
            else
            {
                result = InvalidPage();
            }
        } while (cursor is not null);

        return result;
    }

    private static ClientResult<TTarget> ForwardFailure<TSource, TTarget>(ClientResult<TSource> result)
    {
        return result.Failure == FailureKind.Business
            ? ClientResult<TTarget>.BusinessFailure(result.ErrorCode, result.MessageKey)
            : ClientResult<TTarget>.TechnicalFailure(result.Failure);
    }

    private static ClientResult<bool> InvalidPage()
    {
        return ClientResult<bool>.TechnicalFailure(FailureKind.SerializationFailure);
    }
}

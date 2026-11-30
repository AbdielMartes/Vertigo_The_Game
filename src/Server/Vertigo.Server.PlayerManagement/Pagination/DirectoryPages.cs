using CoreWCF;
using Vertigo.Contracts.Faults;
using Vertigo.Contracts.Models;
using Vertigo.Registration;
using Vertigo.Server.DataAccess.Repositories;

namespace Vertigo.Server.PlayerManagement.Pagination;

public static class DirectoryPages
{
    public const int LegacyMaximumSize = 100;

    public static DirectoryPageRequest<TCursor> RequireRequest<TCursor>(
        DirectoryPageRequest<TCursor>? request, Func<TCursor, bool> isValidCursor) where TCursor : class
    {
        if (request is null || !DirectoryPageLimits.IsValidSize(request.Size)
            || (request.Cursor is { } cursor && !isValidCursor(cursor)))
        {
            throw InvalidRequest();
        }

        return request;
    }

    public static DirectoryPage<TItem, TCursor> Create<TItem, TCursor>(List<TItem> entries, int size,
        Func<TItem, TCursor> createCursor) where TCursor : class
    {
        TCursor? next = null;
        if (entries.Count > size)
        {
            entries.RemoveRange(size, entries.Count - size);
            next = createCursor(entries[^1]);
        }

        return new DirectoryPage<TItem, TCursor> { Items = entries, NextCursor = next };
    }

    public static List<T> TakeOrdered<T>(IEnumerable<T> source, int count, IComparer<T> comparer)
    {
        IComparer<T> reversed = Comparer<T>.Create((left, right) => comparer.Compare(right, left));
        PriorityQueue<T, T> queue = new(count, reversed);
        foreach (T item in source)
        {
            if (queue.Count == count)
            {
                queue.EnqueueDequeue(item, item);
            }
            else
            {
                queue.Enqueue(item, item);
            }
        }

        return queue.UnorderedItems.Select(pair => pair.Element).Order(comparer).ToList();
    }

    public static List<T> RequireLegacyResult<T>(List<T> items)
    {
        if (items.Count > LegacyMaximumSize)
        {
            ServiceFault fault = new()
            {
                ErrorCode = ServiceErrorCodes.DirectoryPagingRequired,
                MessageKey = ServiceMessageKeys.DirectoryPagingRequired
            };
            throw new FaultException<ServiceFault>(fault, new FaultReason(fault.ErrorCode));
        }

        return items;
    }

    public static FaultException<ServiceFault> InvalidRequest()
    {
        ServiceFault fault = new()
        {
            ErrorCode = ServiceErrorCodes.InvalidData,
            MessageKey = ServiceMessageKeys.InvalidData
        };
        return new FaultException<ServiceFault>(fault, new FaultReason(fault.ErrorCode));
    }

    public static bool IsValidPlayer(string? name, Guid id)
    {
        return id != Guid.Empty && !string.IsNullOrWhiteSpace(name)
            && name.Length <= RegistrationRules.UsernameMaximumLength;
    }

    public static bool IsValidPlayerCursor(PlayerDirectoryCursor cursor, PlayerDirectoryKind kind,
        string? lobbyCode = null)
    {
        return cursor.Kind == kind && cursor.LobbyCode == lobbyCode && IsValidPlayer(cursor.Username, cursor.PlayerId);
    }

    public static PlayerNamePageQuery PlayerQuery(int take, PlayerDirectoryCursor? cursor)
    {
        return new PlayerNamePageQuery(take)
        {
            AfterUsername = cursor?.Username,
            AfterPlayerId = cursor?.PlayerId ?? Guid.Empty
        };
    }
}

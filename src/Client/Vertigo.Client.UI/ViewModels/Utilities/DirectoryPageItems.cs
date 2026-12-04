using System;
using Vertigo.Contracts.Models;
using Vertigo.Registration;

namespace Vertigo.Client.UI.ViewModels.Utilities;

internal static class DirectoryPageItems
{
    internal static object? Player(string? username, Guid id)
    {
        return id != Guid.Empty && !string.IsNullOrWhiteSpace(username)
            && username.Length <= RegistrationRules.UsernameMaximumLength ? id : null;
    }

    internal static object? Lobby(string code, int current, int capacity)
    {
        return LobbyCodeRules.TryNormalize(code, out string normalized) && normalized == code
            && capacity is >= 2 and <= 6 && current > 0 && current <= capacity ? code : null;
    }

    internal static bool IsMatchingPlayer(PlayerDirectoryCursor cursor, PlayerDirectoryKind kind,
        (string Username, Guid Id, string? Lobby) entry)
    {
        return cursor.Kind == kind && cursor.LobbyCode == entry.Lobby
            && cursor.PlayerId == entry.Id && cursor.Username == entry.Username;
    }

    internal static DirectoryPageRequest<TCursor> Request<TCursor>(TCursor? cursor) where TCursor : class
    {
        return new DirectoryPageRequest<TCursor> { Cursor = cursor };
    }
}

using System;
using Vertigo.Client.Core.Sessions;
using Vertigo.Client.Networking.Results;
using Vertigo.Contracts.Models;

namespace Vertigo.Client.UI.ViewModels.Utilities;

internal sealed record DirectoryPageSource<TItem, TCursor>(
    Func<(string Token, string Scope, TCursor? Cursor), ClientResult<DirectoryPage<TItem, TCursor>>> Read,
    Func<TItem, object?> Key,
    Func<TCursor, TItem, string, bool> MatchesCursor) where TCursor : class;

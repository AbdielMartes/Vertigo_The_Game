using System.Collections.Concurrent;
using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Vertigo.Server.Matchmaking.Tests.Transport;

internal sealed class PagingCommandRecorder : DbCommandInterceptor
{
    internal ConcurrentQueue<string> Reads { get; } = new();

    public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData,
        InterceptionResult<DbDataReader> result)
    {
        string sql = command.CommandText;
        if (sql.StartsWith("SELECT ", StringComparison.Ordinal) && sql.Contains("ORDER BY", StringComparison.Ordinal)
            && (sql.Contains("TOP(", StringComparison.Ordinal) || sql.Contains("LIMIT", StringComparison.Ordinal)))
        {
            Reads.Enqueue(sql);
        }

        return result;
    }
}

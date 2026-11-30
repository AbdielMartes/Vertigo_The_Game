namespace Vertigo.Server.DataAccess.Repositories;

public sealed record BlockedDirectoryRow(DirectoryPlayerRow Player, DateTime BlockedAt);

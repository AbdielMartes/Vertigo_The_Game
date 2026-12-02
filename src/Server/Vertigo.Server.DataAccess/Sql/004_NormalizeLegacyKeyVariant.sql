-- The inspector has verified the three typed columns with equivalent zero defaults and the missing indexes.
DECLARE @LegacyDefaults CURSOR;
SET @LegacyDefaults = CURSOR LOCAL FAST_FORWARD FOR
    SELECT t.name, c.name, d.name, expected.DefaultType
    FROM (VALUES (N'Players', N'IsEmailVerified', N'bit'),
                 (N'Friendships', N'Status', N'tinyint'),
                 (N'SessionTokens', N'IsRevoked', N'bit')) AS expected(TableName, ColumnName, DefaultType)
    JOIN sys.tables t ON t.object_id = OBJECT_ID(N'dbo.' + expected.TableName, 'U')
    JOIN sys.columns c ON c.object_id = t.object_id AND c.name = expected.ColumnName
    JOIN sys.default_constraints d ON d.object_id = c.default_object_id;

DECLARE @DefaultTable sysname, @DefaultColumn sysname, @PreviousDefault sysname, @DefaultType sysname;
OPEN @LegacyDefaults;
FETCH NEXT FROM @LegacyDefaults INTO @DefaultTable, @DefaultColumn, @PreviousDefault, @DefaultType;
WHILE @@FETCH_STATUS = 0
BEGIN
    DECLARE @Target nvarchar(258) = N'dbo.' + QUOTENAME(@DefaultTable);
    DECLARE @DropDefault nvarchar(max) = N'ALTER TABLE ' + @Target + N' DROP CONSTRAINT '
        + QUOTENAME(@PreviousDefault) + N';';
    DECLARE @AddDefault nvarchar(max) = N'ALTER TABLE ' + @Target + N' ADD CONSTRAINT '
        + QUOTENAME(N'DF_' + @DefaultTable + N'_' + @DefaultColumn)
        + N' DEFAULT CAST(0 AS ' + @DefaultType + N') FOR ' + QUOTENAME(@DefaultColumn) + N';';
    EXEC sys.sp_executesql @DropDefault;
    EXEC sys.sp_executesql @AddDefault;
    FETCH NEXT FROM @LegacyDefaults INTO @DefaultTable, @DefaultColumn, @PreviousDefault, @DefaultType;
END;
CLOSE @LegacyDefaults;
DEALLOCATE @LegacyDefaults;

CREATE INDEX IX_BlockedPlayers_BlockedId ON dbo.BlockedPlayers (BlockedId);
CREATE INDEX IX_Friendships_AddresseeId ON dbo.Friendships (AddresseeId);
CREATE INDEX IX_MatchHistory_WinnerId ON dbo.MatchHistory (WinnerId);
CREATE INDEX IX_SessionTokens_PlayerId ON dbo.SessionTokens (PlayerId);

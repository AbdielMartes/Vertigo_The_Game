IF OBJECT_ID(N'[dbo].[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [dbo].[__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201081210_InitialVertigoSchema'
)
BEGIN
    DECLARE @AllowHistorical bit = 1;
    DECLARE @HasApplicationTables bit = 0;
    DECLARE @AdoptLegacyKeyVariant bit = 0;
    IF EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped = 0
        AND object_id <> ISNULL(OBJECT_ID(N'dbo.__EFMigrationsHistory'), -1))
        SET @HasApplicationTables = 1;

    IF @HasApplicationTables = 0 AND @AllowHistorical = 0
        THROW 51033, 'The database schema is not a recognized Vértigo version.', 1;

    IF EXISTS (SELECT 1 FROM sys.objects WHERE is_ms_shipped = 0
        AND type IN ('TR', 'P', 'PC', 'V', 'SN', 'FN', 'IF', 'TF', 'FS', 'FT', 'SO'))
        THROW 51033, 'The database schema is not a recognized Vértigo version.', 1;

    IF @HasApplicationTables = 1
    BEGIN
        IF EXISTS (
            SELECT 1 FROM sys.columns
            WHERE object_id = OBJECT_ID(N'dbo.Players')
              AND ((name = N'Username' AND max_length <> 40 AND (@AllowHistorical = 0 OR max_length <> 64))
                OR (name = N'Email' AND max_length <> 140 AND (@AllowHistorical = 0 OR max_length <> 240))))
            THROW 51033, 'The database schema is not a recognized Vértigo version.', 1;

        DECLARE @Names TABLE (PreviousName sysname PRIMARY KEY, CurrentName sysname NOT NULL);
        IF @AllowHistorical = 1
        INSERT INTO @Names VALUES
            (N'AK_Players_Email', N'UQ_Players_Email'),
            (N'AK_Players_Username', N'UQ_Players_Username'),
            (N'AK_SessionTokens_TokenValue', N'UQ_SessionTokens_TokenValue'),
            (N'CK_Blocked_NotSelf', N'CK_BlockedPlayers_NotSelf'),
            (N'CK_Friendship_NotSelf', N'CK_Friendships_NotSelf'),
            (N'UQ_Blocked_Pair', N'UQ_BlockedPlayers_Pair'),
            (N'UQ_Friendship_Pair', N'UQ_Friendships_Pair');

        IF @AllowHistorical = 1 AND COL_LENGTH(N'dbo.Players', N'Username') = 40
            AND COL_LENGTH(N'dbo.Players', N'Email') = 140 AND COL_LENGTH(N'dbo.Players', N'CountryCode') = 2
        BEGIN
            DECLARE @GeneratedKeys TABLE (PreviousName sysname PRIMARY KEY, CurrentName sysname NOT NULL);
            INSERT INTO @GeneratedKeys
                SELECT k.name, expected.CurrentName
                FROM (VALUES
                    (N'Players', N'PlayerId', 'PK', N'PK_Players'),
                    (N'PlayerStats', N'PlayerId', 'PK', N'PK_PlayerStats'),
                    (N'SessionTokens', N'TokenId', 'PK', N'PK_SessionTokens'),
                    (N'Friendships', N'FriendshipId', 'PK', N'PK_Friendships'),
                    (N'BlockedPlayers', N'BlockId', 'PK', N'PK_BlockedPlayers'),
                    (N'MatchHistory', N'MatchId', 'PK', N'PK_MatchHistory'),
                    (N'Players', N'Username', 'UQ', N'UQ_Players_Username'),
                    (N'Players', N'Email', 'UQ', N'UQ_Players_Email'),
                    (N'SessionTokens', N'TokenValue', 'UQ', N'UQ_SessionTokens_TokenValue')
                ) AS expected(TableName, ColumnName, KeyType, CurrentName)
                JOIN sys.key_constraints k ON k.parent_object_id = OBJECT_ID(N'dbo.' + expected.TableName, 'U')
                    AND k.type = expected.KeyType
                JOIN sys.index_columns ic ON ic.object_id = k.parent_object_id
                    AND ic.index_id = k.unique_index_id AND ic.key_ordinal = 1
                JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                    AND c.name = expected.ColumnName
                -- The older length upgrade recreated two keys under their original generated names.
                WHERE k.is_system_named = 1 OR (expected.TableName = N'Players' AND expected.KeyType = 'UQ'
                    AND ((expected.ColumnName = N'Username' AND k.name = N'UQ__Players__536C85E4B320C8E0')
                      OR (expected.ColumnName = N'Email' AND k.name = N'UQ__Players__A9D10534FCD6FC45')));

            -- Match this key family only against the exact legacy shape below, never the canonical shape.
            IF (SELECT COUNT(*) FROM @GeneratedKeys) = 9
                AND (SELECT COUNT(DISTINCT CurrentName) FROM @GeneratedKeys) = 9
            BEGIN
                INSERT INTO @Names SELECT PreviousName, CurrentName FROM @GeneratedKeys;
                SET @AdoptLegacyKeyVariant = 1;
            END;
        END;

        DECLARE @Tables TABLE (Id int PRIMARY KEY, Name nvarchar(257) NOT NULL);
        INSERT INTO @Tables
            SELECT object_id, CONCAT(SCHEMA_NAME(schema_id), N'.', name)
            FROM sys.tables WHERE is_ms_shipped = 0
              AND object_id <> ISNULL(OBJECT_ID(N'dbo.__EFMigrationsHistory'), -1);

        DECLARE @Shape TABLE (Item nvarchar(1000) NOT NULL);
        INSERT INTO @Shape SELECT CONCAT(N'T|', t.Name, N'|', s.temporal_type, N'|', s.is_memory_optimized)
            FROM @Tables t JOIN sys.tables s ON s.object_id = t.Id;

        INSERT INTO @Shape
            SELECT CONCAT(N'C|', t.Name, N'|', c.name, N'|', ty.name, N'|',
                CASE WHEN t.Name = N'dbo.Players' AND c.name = N'Username' THEN 40
                     WHEN t.Name = N'dbo.Players' AND c.name = N'Email' THEN 140 ELSE c.max_length END,
                N'|', c.precision, N'|', c.scale, N'|', c.is_nullable, N'|', c.is_identity, N'|',
                c.is_computed, N'|', c.is_sparse, N'|', c.is_rowguidcol, N'|', c.generated_always_type, N'|',
                CASE WHEN c.collation_name IS NULL THEN N'-'
                     WHEN c.collation_name = CONVERT(sysname, DATABASEPROPERTYEX(DB_NAME(), 'Collation'))
                     THEN N'default' ELSE c.collation_name END,
                N'|', LOWER(REPLACE(REPLACE(REPLACE(d.definition, N'(', N''), N')', N''), N' ', N'')))
            FROM @Tables t JOIN sys.columns c ON c.object_id = t.Id
            JOIN sys.types ty ON ty.user_type_id = c.user_type_id
            LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id;

        IF @AllowHistorical = 1 AND COL_LENGTH(N'dbo.Players', N'CountryCode') IS NULL
            INSERT INTO @Shape VALUES (N'C|dbo.Players|CountryCode|varchar|2|0|0|1|0|0|0|0|0|default|');

        INSERT INTO @Shape
            SELECT CONCAT(N'I|', t.Name, N'|', COALESCE(m.CurrentName, i.name), N'|', i.type, N'|',
                i.is_unique, N'|', i.is_primary_key, N'|', i.is_unique_constraint, N'|', i.is_disabled,
                N'|', i.ignore_dup_key, N'|', i.has_filter, N'|', i.filter_definition, N'|', c.name, N'|',
                ic.key_ordinal, N'|', ic.is_descending_key, N'|', ic.is_included_column)
            FROM @Tables t JOIN sys.indexes i ON i.object_id = t.Id AND i.index_id > 0
            JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
            LEFT JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
            LEFT JOIN @Names m ON m.PreviousName = i.name;

        INSERT INTO @Shape
            SELECT CONCAT(N'F|', t.Name, N'|', f.name, N'|', SCHEMA_NAME(p.schema_id), N'.', p.name, N'|',
                c.name, N'|', r.name, N'|', fc.constraint_column_id, N'|', f.delete_referential_action,
                N'|', f.update_referential_action, N'|', f.is_disabled, N'|', f.is_not_trusted,
                N'|', f.is_not_for_replication)
            FROM @Tables t JOIN sys.foreign_keys f ON f.parent_object_id = t.Id
            JOIN sys.foreign_key_columns fc ON fc.constraint_object_id = f.object_id
            JOIN sys.tables p ON p.object_id = fc.referenced_object_id
            JOIN sys.columns c ON c.object_id = t.Id AND c.column_id = fc.parent_column_id
            JOIN sys.columns r ON r.object_id = p.object_id AND r.column_id = fc.referenced_column_id;

        INSERT INTO @Shape
            SELECT CONCAT(N'K|', t.Name, N'|', COALESCE(m.CurrentName, k.name), N'|', k.parent_column_id,
                N'|', k.is_disabled, N'|', k.is_not_trusted, N'|', k.is_not_for_replication, N'|',
                LOWER(REPLACE(REPLACE(REPLACE(k.definition, N'(', N''), N')', N''), N' ', N'')))
            FROM @Tables t JOIN sys.check_constraints k ON k.parent_object_id = t.Id
            LEFT JOIN @Names m ON m.PreviousName = k.name;

        -- Canonical catalog rows from the reviewed EF Core initial model.
        DECLARE @Signature varbinary(32);
        SELECT @Signature = HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), Item), NCHAR(10))
            WITHIN GROUP (ORDER BY Item COLLATE Latin1_General_100_BIN2)) FROM @Shape;
        DECLARE @ExpectedSignature varbinary(32) = 0x336EA7F734EE2B45C1CB3E7E88ECDA95D8D27C80779E225A6E4768BA62E27EDF;
        IF @AdoptLegacyKeyVariant = 1
            SET @ExpectedSignature = 0x31C0E4B775D4139473332A02665776B887C33256C2C73043208A0E4E0CDA5AB2;
        IF @Signature <> @ExpectedSignature OR @Signature IS NULL
            THROW 51033, 'The database schema is not a recognized Vértigo version.', 1;
    END;
    IF @HasApplicationTables = 0
    BEGIN
    CREATE TABLE [dbo].[Players] (
        [PlayerId] uniqueidentifier NOT NULL DEFAULT (NEWID()),
        [Username] nvarchar(20) NOT NULL,
        [Email] nvarchar(70) NOT NULL,
        [PasswordHash] nvarchar(256) NOT NULL,
        [PasswordSalt] nvarchar(128) NOT NULL,
        [AvatarId] int NULL,
        [CountryCode] varchar(2) NULL,
        [IsEmailVerified] bit NOT NULL DEFAULT CAST(0 AS bit),
        [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [LastLoginAt] datetime2 NULL,
        CONSTRAINT [PK_Players] PRIMARY KEY ([PlayerId]),
        CONSTRAINT [UQ_Players_Email] UNIQUE ([Email]),
        CONSTRAINT [UQ_Players_Username] UNIQUE ([Username])
    );

    CREATE TABLE [dbo].[BlockedPlayers] (
        [BlockId] uniqueidentifier NOT NULL DEFAULT (NEWID()),
        [BlockerId] uniqueidentifier NOT NULL,
        [BlockedId] uniqueidentifier NOT NULL,
        [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_BlockedPlayers] PRIMARY KEY ([BlockId]),
        CONSTRAINT [UQ_BlockedPlayers_Pair] UNIQUE ([BlockerId], [BlockedId]),
        CONSTRAINT [CK_BlockedPlayers_NotSelf] CHECK ([BlockerId] <> [BlockedId]),
        CONSTRAINT [FK_BlockedPlayers_Blocked] FOREIGN KEY ([BlockedId]) REFERENCES [dbo].[Players] ([PlayerId]),
        CONSTRAINT [FK_BlockedPlayers_Blocker] FOREIGN KEY ([BlockerId]) REFERENCES [dbo].[Players] ([PlayerId])
    );

    CREATE TABLE [dbo].[Friendships] (
        [FriendshipId] uniqueidentifier NOT NULL DEFAULT (NEWID()),
        [RequesterId] uniqueidentifier NOT NULL,
        [AddresseeId] uniqueidentifier NOT NULL,
        [Status] tinyint NOT NULL DEFAULT CAST(0 AS tinyint),
        [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [UpdatedAt] datetime NULL,
        CONSTRAINT [PK_Friendships] PRIMARY KEY ([FriendshipId]),
        CONSTRAINT [UQ_Friendships_Pair] UNIQUE ([RequesterId], [AddresseeId]),
        CONSTRAINT [CK_Friendships_NotSelf] CHECK ([RequesterId] <> [AddresseeId]),
        CONSTRAINT [FK_Friendships_Addressee] FOREIGN KEY ([AddresseeId]) REFERENCES [dbo].[Players] ([PlayerId]),
        CONSTRAINT [FK_Friendships_Requester] FOREIGN KEY ([RequesterId]) REFERENCES [dbo].[Players] ([PlayerId])
    );

    CREATE TABLE [dbo].[MatchHistory] (
        [MatchId] uniqueidentifier NOT NULL DEFAULT (NEWID()),
        [PlayedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [RoundsPlayed] int NOT NULL DEFAULT 3,
        [WinnerId] uniqueidentifier NULL,
        [WinningHeight] int NOT NULL DEFAULT 0,
        CONSTRAINT [PK_MatchHistory] PRIMARY KEY ([MatchId]),
        CONSTRAINT [FK_MatchHistory_Winner] FOREIGN KEY ([WinnerId]) REFERENCES [dbo].[Players] ([PlayerId])
    );

    CREATE TABLE [dbo].[PlayerStats] (
        [PlayerId] uniqueidentifier NOT NULL,
        [MatchesPlayed] int NOT NULL DEFAULT 0,
        [MatchesWon] int NOT NULL DEFAULT 0,
        [TotalFloorsBuilt] int NOT NULL DEFAULT 0,
        [HighestSkyscraper] int NOT NULL DEFAULT 0,
        CONSTRAINT [PK_PlayerStats] PRIMARY KEY ([PlayerId]),
        CONSTRAINT [FK_PlayerStats_Players] FOREIGN KEY ([PlayerId]) REFERENCES [dbo].[Players] ([PlayerId]) ON DELETE CASCADE
    );

    CREATE TABLE [dbo].[SessionTokens] (
        [TokenId] uniqueidentifier NOT NULL DEFAULT (NEWID()),
        [PlayerId] uniqueidentifier NOT NULL,
        [TokenValue] nvarchar(128) NOT NULL,
        [ExpiresAt] datetime2 NOT NULL,
        [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [IsRevoked] bit NOT NULL DEFAULT CAST(0 AS bit),
        CONSTRAINT [PK_SessionTokens] PRIMARY KEY ([TokenId]),
        CONSTRAINT [UQ_SessionTokens_TokenValue] UNIQUE ([TokenValue]),
        CONSTRAINT [FK_SessionTokens_Players] FOREIGN KEY ([PlayerId]) REFERENCES [dbo].[Players] ([PlayerId]) ON DELETE CASCADE
    );

    CREATE INDEX [IX_BlockedPlayers_BlockedId] ON [dbo].[BlockedPlayers] ([BlockedId]);

    CREATE INDEX [IX_Friendships_AddresseeId] ON [dbo].[Friendships] ([AddresseeId]);

    CREATE INDEX [IX_MatchHistory_WinnerId] ON [dbo].[MatchHistory] ([WinnerId]);

    CREATE INDEX [IX_Players_Username] ON [dbo].[Players] ([Username]);

    CREATE INDEX [IX_PlayerStats_Ranking] ON [dbo].[PlayerStats] ([MatchesWon] DESC, [TotalFloorsBuilt] DESC);

    CREATE INDEX [IX_SessionTokens_PlayerId] ON [dbo].[SessionTokens] ([PlayerId]);

    CREATE INDEX [IX_SessionTokens_TokenValue] ON [dbo].[SessionTokens] ([TokenValue]);

    END
    ELSE
    BEGIN
    IF COL_LENGTH(N'dbo.Players', N'Username') = 64 OR COL_LENGTH(N'dbo.Players', N'Email') = 240
    BEGIN
        -- Lock registration rows until EF commits the schema and history in the same transaction.
        EXEC sys.sp_executesql N'
            IF EXISTS (SELECT 1 FROM dbo.Players WITH (TABLOCKX, HOLDLOCK)
                       WHERE DATALENGTH(Username) > 40 OR DATALENGTH(Email) > 140)
                THROW 51034, ''Existing usernames or emails exceed the registration limits.'', 1;';
    END;

    DECLARE @Previous sysname;
    DECLARE @Current sysname;
    DECLARE @NamesToRename CURSOR;
    SET @NamesToRename = CURSOR LOCAL FAST_FORWARD FOR
        SELECT m.PreviousName, m.CurrentName FROM @Names m
        JOIN sys.objects o ON o.name = m.PreviousName AND o.schema_id = SCHEMA_ID(N'dbo');
    OPEN @NamesToRename;
    FETCH NEXT FROM @NamesToRename INTO @Previous, @Current;
    WHILE @@FETCH_STATUS = 0
    BEGIN
        DECLARE @Qualified nvarchar(258) = CONCAT(N'dbo.', QUOTENAME(@Previous));
        EXEC sys.sp_rename @objname = @Qualified, @newname = @Current, @objtype = N'OBJECT';
        FETCH NEXT FROM @NamesToRename INTO @Previous, @Current;
    END;
    CLOSE @NamesToRename;
    DEALLOCATE @NamesToRename;

    IF COL_LENGTH(N'dbo.Players', N'Username') = 64
    BEGIN
        DROP INDEX IX_Players_Username ON dbo.Players;
        ALTER TABLE dbo.Players DROP CONSTRAINT UQ_Players_Username;
        ALTER TABLE dbo.Players ALTER COLUMN Username nvarchar(20) COLLATE DATABASE_DEFAULT NOT NULL;
        ALTER TABLE dbo.Players ADD CONSTRAINT UQ_Players_Username UNIQUE (Username);
        CREATE INDEX IX_Players_Username ON dbo.Players (Username);
    END;

    IF COL_LENGTH(N'dbo.Players', N'Email') = 240
    BEGIN
        ALTER TABLE dbo.Players DROP CONSTRAINT UQ_Players_Email;
        ALTER TABLE dbo.Players ALTER COLUMN Email nvarchar(70) COLLATE DATABASE_DEFAULT NOT NULL;
        ALTER TABLE dbo.Players ADD CONSTRAINT UQ_Players_Email UNIQUE (Email);
    END;

    IF COL_LENGTH(N'dbo.Players', N'CountryCode') IS NULL
        ALTER TABLE dbo.Players ADD CountryCode varchar(2) NULL;

        IF @AdoptLegacyKeyVariant = 1
        BEGIN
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

        END;
    END;
END;

GO

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201081210_InitialVertigoSchema'
)
BEGIN
    DECLARE @AllowHistorical bit = 0;
    DECLARE @HasApplicationTables bit = 0;
    DECLARE @AdoptLegacyKeyVariant bit = 0;
    IF EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped = 0
        AND object_id <> ISNULL(OBJECT_ID(N'dbo.__EFMigrationsHistory'), -1))
        SET @HasApplicationTables = 1;

    IF @HasApplicationTables = 0 AND @AllowHistorical = 0
        THROW 51033, 'The database schema is not a recognized Vértigo version.', 1;

    IF EXISTS (SELECT 1 FROM sys.objects WHERE is_ms_shipped = 0
        AND type IN ('TR', 'P', 'PC', 'V', 'SN', 'FN', 'IF', 'TF', 'FS', 'FT', 'SO'))
        THROW 51033, 'The database schema is not a recognized Vértigo version.', 1;

    IF @HasApplicationTables = 1
    BEGIN
        IF EXISTS (
            SELECT 1 FROM sys.columns
            WHERE object_id = OBJECT_ID(N'dbo.Players')
              AND ((name = N'Username' AND max_length <> 40 AND (@AllowHistorical = 0 OR max_length <> 64))
                OR (name = N'Email' AND max_length <> 140 AND (@AllowHistorical = 0 OR max_length <> 240))))
            THROW 51033, 'The database schema is not a recognized Vértigo version.', 1;

        DECLARE @Names TABLE (PreviousName sysname PRIMARY KEY, CurrentName sysname NOT NULL);
        IF @AllowHistorical = 1
        INSERT INTO @Names VALUES
            (N'AK_Players_Email', N'UQ_Players_Email'),
            (N'AK_Players_Username', N'UQ_Players_Username'),
            (N'AK_SessionTokens_TokenValue', N'UQ_SessionTokens_TokenValue'),
            (N'CK_Blocked_NotSelf', N'CK_BlockedPlayers_NotSelf'),
            (N'CK_Friendship_NotSelf', N'CK_Friendships_NotSelf'),
            (N'UQ_Blocked_Pair', N'UQ_BlockedPlayers_Pair'),
            (N'UQ_Friendship_Pair', N'UQ_Friendships_Pair');

        IF @AllowHistorical = 1 AND COL_LENGTH(N'dbo.Players', N'Username') = 40
            AND COL_LENGTH(N'dbo.Players', N'Email') = 140 AND COL_LENGTH(N'dbo.Players', N'CountryCode') = 2
        BEGIN
            DECLARE @GeneratedKeys TABLE (PreviousName sysname PRIMARY KEY, CurrentName sysname NOT NULL);
            INSERT INTO @GeneratedKeys
                SELECT k.name, expected.CurrentName
                FROM (VALUES
                    (N'Players', N'PlayerId', 'PK', N'PK_Players'),
                    (N'PlayerStats', N'PlayerId', 'PK', N'PK_PlayerStats'),
                    (N'SessionTokens', N'TokenId', 'PK', N'PK_SessionTokens'),
                    (N'Friendships', N'FriendshipId', 'PK', N'PK_Friendships'),
                    (N'BlockedPlayers', N'BlockId', 'PK', N'PK_BlockedPlayers'),
                    (N'MatchHistory', N'MatchId', 'PK', N'PK_MatchHistory'),
                    (N'Players', N'Username', 'UQ', N'UQ_Players_Username'),
                    (N'Players', N'Email', 'UQ', N'UQ_Players_Email'),
                    (N'SessionTokens', N'TokenValue', 'UQ', N'UQ_SessionTokens_TokenValue')
                ) AS expected(TableName, ColumnName, KeyType, CurrentName)
                JOIN sys.key_constraints k ON k.parent_object_id = OBJECT_ID(N'dbo.' + expected.TableName, 'U')
                    AND k.type = expected.KeyType
                JOIN sys.index_columns ic ON ic.object_id = k.parent_object_id
                    AND ic.index_id = k.unique_index_id AND ic.key_ordinal = 1
                JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
                    AND c.name = expected.ColumnName
                -- The older length upgrade recreated two keys under their original generated names.
                WHERE k.is_system_named = 1 OR (expected.TableName = N'Players' AND expected.KeyType = 'UQ'
                    AND ((expected.ColumnName = N'Username' AND k.name = N'UQ__Players__536C85E4B320C8E0')
                      OR (expected.ColumnName = N'Email' AND k.name = N'UQ__Players__A9D10534FCD6FC45')));

            -- Match this key family only against the exact legacy shape below, never the canonical shape.
            IF (SELECT COUNT(*) FROM @GeneratedKeys) = 9
                AND (SELECT COUNT(DISTINCT CurrentName) FROM @GeneratedKeys) = 9
            BEGIN
                INSERT INTO @Names SELECT PreviousName, CurrentName FROM @GeneratedKeys;
                SET @AdoptLegacyKeyVariant = 1;
            END;
        END;

        DECLARE @Tables TABLE (Id int PRIMARY KEY, Name nvarchar(257) NOT NULL);
        INSERT INTO @Tables
            SELECT object_id, CONCAT(SCHEMA_NAME(schema_id), N'.', name)
            FROM sys.tables WHERE is_ms_shipped = 0
              AND object_id <> ISNULL(OBJECT_ID(N'dbo.__EFMigrationsHistory'), -1);

        DECLARE @Shape TABLE (Item nvarchar(1000) NOT NULL);
        INSERT INTO @Shape SELECT CONCAT(N'T|', t.Name, N'|', s.temporal_type, N'|', s.is_memory_optimized)
            FROM @Tables t JOIN sys.tables s ON s.object_id = t.Id;

        INSERT INTO @Shape
            SELECT CONCAT(N'C|', t.Name, N'|', c.name, N'|', ty.name, N'|',
                CASE WHEN t.Name = N'dbo.Players' AND c.name = N'Username' THEN 40
                     WHEN t.Name = N'dbo.Players' AND c.name = N'Email' THEN 140 ELSE c.max_length END,
                N'|', c.precision, N'|', c.scale, N'|', c.is_nullable, N'|', c.is_identity, N'|',
                c.is_computed, N'|', c.is_sparse, N'|', c.is_rowguidcol, N'|', c.generated_always_type, N'|',
                CASE WHEN c.collation_name IS NULL THEN N'-'
                     WHEN c.collation_name = CONVERT(sysname, DATABASEPROPERTYEX(DB_NAME(), 'Collation'))
                     THEN N'default' ELSE c.collation_name END,
                N'|', LOWER(REPLACE(REPLACE(REPLACE(d.definition, N'(', N''), N')', N''), N' ', N'')))
            FROM @Tables t JOIN sys.columns c ON c.object_id = t.Id
            JOIN sys.types ty ON ty.user_type_id = c.user_type_id
            LEFT JOIN sys.default_constraints d ON d.object_id = c.default_object_id;

        IF @AllowHistorical = 1 AND COL_LENGTH(N'dbo.Players', N'CountryCode') IS NULL
            INSERT INTO @Shape VALUES (N'C|dbo.Players|CountryCode|varchar|2|0|0|1|0|0|0|0|0|default|');

        INSERT INTO @Shape
            SELECT CONCAT(N'I|', t.Name, N'|', COALESCE(m.CurrentName, i.name), N'|', i.type, N'|',
                i.is_unique, N'|', i.is_primary_key, N'|', i.is_unique_constraint, N'|', i.is_disabled,
                N'|', i.ignore_dup_key, N'|', i.has_filter, N'|', i.filter_definition, N'|', c.name, N'|',
                ic.key_ordinal, N'|', ic.is_descending_key, N'|', ic.is_included_column)
            FROM @Tables t JOIN sys.indexes i ON i.object_id = t.Id AND i.index_id > 0
            JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
            LEFT JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
            LEFT JOIN @Names m ON m.PreviousName = i.name;

        INSERT INTO @Shape
            SELECT CONCAT(N'F|', t.Name, N'|', f.name, N'|', SCHEMA_NAME(p.schema_id), N'.', p.name, N'|',
                c.name, N'|', r.name, N'|', fc.constraint_column_id, N'|', f.delete_referential_action,
                N'|', f.update_referential_action, N'|', f.is_disabled, N'|', f.is_not_trusted,
                N'|', f.is_not_for_replication)
            FROM @Tables t JOIN sys.foreign_keys f ON f.parent_object_id = t.Id
            JOIN sys.foreign_key_columns fc ON fc.constraint_object_id = f.object_id
            JOIN sys.tables p ON p.object_id = fc.referenced_object_id
            JOIN sys.columns c ON c.object_id = t.Id AND c.column_id = fc.parent_column_id
            JOIN sys.columns r ON r.object_id = p.object_id AND r.column_id = fc.referenced_column_id;

        INSERT INTO @Shape
            SELECT CONCAT(N'K|', t.Name, N'|', COALESCE(m.CurrentName, k.name), N'|', k.parent_column_id,
                N'|', k.is_disabled, N'|', k.is_not_trusted, N'|', k.is_not_for_replication, N'|',
                LOWER(REPLACE(REPLACE(REPLACE(k.definition, N'(', N''), N')', N''), N' ', N'')))
            FROM @Tables t JOIN sys.check_constraints k ON k.parent_object_id = t.Id
            LEFT JOIN @Names m ON m.PreviousName = k.name;

        -- Canonical catalog rows from the reviewed EF Core initial model.
        DECLARE @Signature varbinary(32);
        SELECT @Signature = HASHBYTES('SHA2_256', STRING_AGG(CONVERT(nvarchar(max), Item), NCHAR(10))
            WITHIN GROUP (ORDER BY Item COLLATE Latin1_General_100_BIN2)) FROM @Shape;
        DECLARE @ExpectedSignature varbinary(32) = 0x336EA7F734EE2B45C1CB3E7E88ECDA95D8D27C80779E225A6E4768BA62E27EDF;
        IF @AdoptLegacyKeyVariant = 1
            SET @ExpectedSignature = 0x31C0E4B775D4139473332A02665776B887C33256C2C73043208A0E4E0CDA5AB2;
        IF @Signature <> @ExpectedSignature OR @Signature IS NULL
            THROW 51033, 'The database schema is not a recognized Vértigo version.', 1;
    END;
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201081210_InitialVertigoSchema'
)
BEGIN
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261201081210_InitialVertigoSchema', N'11.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203060623_EmailVerificationChallenges'
)
BEGIN
    CREATE TABLE [dbo].[EmailVerificationChallenges] (
        [ChallengeId] uniqueidentifier NOT NULL,
        [Purpose] tinyint NOT NULL,
        [OperationId] uniqueidentifier NOT NULL,
        [AccountId] uniqueidentifier NULL,
        [SessionId] uniqueidentifier NULL,
        [RecipientKey] char(64) NOT NULL,
        [SourceKey] char(64) NOT NULL,
        [Verifier] binary(32) NOT NULL,
        [IssuedAtUtc] datetimeoffset NOT NULL,
        [ExpiresAtUtc] datetimeoffset NOT NULL,
        [LastFailedAtUtc] datetimeoffset NULL,
        [ConsumedAtUtc] datetimeoffset NULL,
        [FailedAttempts] int NOT NULL,
        [State] tinyint NOT NULL,
        CONSTRAINT [PK_EmailVerificationChallenges] PRIMARY KEY ([ChallengeId]),
        CONSTRAINT [CK_EmailVerification_Attempts] CHECK ([FailedAttempts] BETWEEN 0 AND 5),
        CONSTRAINT [CK_EmailVerification_Consumed] CHECK (([State] = 2 AND [ConsumedAtUtc] IS NOT NULL) OR ([State] <> 2 AND [ConsumedAtUtc] IS NULL)),
        CONSTRAINT [CK_EmailVerification_Purpose] CHECK ([Purpose] BETWEEN 0 AND 4),
        CONSTRAINT [CK_EmailVerification_State] CHECK ([State] BETWEEN 0 AND 3),
        CONSTRAINT [CK_EmailVerification_Times] CHECK ([ExpiresAtUtc] > [IssuedAtUtc])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203060623_EmailVerificationChallenges'
)
BEGIN
    EXEC(N'CREATE INDEX [IX_EmailVerification_Account] ON [dbo].[EmailVerificationChallenges] ([Purpose], [AccountId], [IssuedAtUtc]) WHERE [AccountId] IS NOT NULL');
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203060623_EmailVerificationChallenges'
)
BEGIN
    CREATE INDEX [IX_EmailVerification_Expiration] ON [dbo].[EmailVerificationChallenges] ([ExpiresAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203060623_EmailVerificationChallenges'
)
BEGIN
    CREATE INDEX [IX_EmailVerification_Operation] ON [dbo].[EmailVerificationChallenges] ([Purpose], [OperationId], [IssuedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203060623_EmailVerificationChallenges'
)
BEGIN
    CREATE INDEX [IX_EmailVerification_Recipient] ON [dbo].[EmailVerificationChallenges] ([Purpose], [RecipientKey], [IssuedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203060623_EmailVerificationChallenges'
)
BEGIN
    CREATE INDEX [IX_EmailVerification_Source] ON [dbo].[EmailVerificationChallenges] ([SourceKey], [IssuedAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203060623_EmailVerificationChallenges'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_EmailVerification_OpenOperation] ON [dbo].[EmailVerificationChallenges] ([Purpose], [OperationId]) WHERE [State] IN (0,1)');
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203060623_EmailVerificationChallenges'
)
BEGIN
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203060623_EmailVerificationChallenges', N'11.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203070720_VerifiedAccountAccess'
)
BEGIN
    UPDATE dbo.Players SET IsEmailVerified = 0 WHERE IsEmailVerified = 1;
    UPDATE dbo.SessionTokens SET IsRevoked = 1 WHERE IsRevoked = 0;
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203070720_VerifiedAccountAccess'
)
BEGIN
    CREATE TABLE [dbo].[PendingAccess] (
        [OperationId] uniqueidentifier NOT NULL,
        [Purpose] tinyint NOT NULL,
        [PlayerId] uniqueidentifier NULL,
        [Username] nvarchar(20) NOT NULL,
        [Email] nvarchar(70) NOT NULL,
        [PasswordHash] nvarchar(256) NULL,
        [PasswordSalt] nvarchar(128) NULL,
        [SecurityBinding] binary(32) NULL,
        [Language] varchar(2) NOT NULL,
        [ExpiresAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_PendingAccess] PRIMARY KEY ([OperationId]),
        CONSTRAINT [CK_PendingAccess_Purpose] CHECK (([Purpose] = 0 AND [PlayerId] IS NULL AND [PasswordHash] IS NOT NULL
        AND [PasswordSalt] IS NOT NULL AND [SecurityBinding] IS NULL)
    OR ([Purpose] = 1 AND [PlayerId] IS NOT NULL AND [PasswordHash] IS NULL
        AND [PasswordSalt] IS NULL AND [SecurityBinding] IS NOT NULL))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203070720_VerifiedAccountAccess'
)
BEGIN
    CREATE TABLE [dbo].[TrustedDevices] (
        [PlayerId] uniqueidentifier NOT NULL,
        [CredentialKey] char(64) NOT NULL,
        [SecurityBinding] binary(32) NOT NULL,
        [ExpiresAtUtc] datetimeoffset NOT NULL,
        CONSTRAINT [PK_TrustedDevices] PRIMARY KEY ([PlayerId], [CredentialKey]),
        CONSTRAINT [FK_TrustedDevices_Players_PlayerId] FOREIGN KEY ([PlayerId]) REFERENCES [dbo].[Players] ([PlayerId]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203070720_VerifiedAccountAccess'
)
BEGIN
    CREATE INDEX [IX_PendingAccess_ExpiresAtUtc] ON [dbo].[PendingAccess] ([ExpiresAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203070720_VerifiedAccountAccess'
)
BEGIN
    CREATE INDEX [IX_TrustedDevices_ExpiresAtUtc] ON [dbo].[TrustedDevices] ([ExpiresAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203070720_VerifiedAccountAccess'
)
BEGIN
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203070720_VerifiedAccountAccess', N'11.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203075028_AccountSecurityChanges'
)
BEGIN
    CREATE TABLE [dbo].[PendingSecurityChanges] (
        [OperationId] uniqueidentifier NOT NULL,
        [PlayerId] uniqueidentifier NOT NULL,
        [SessionId] uniqueidentifier NOT NULL,
        [CurrentEmail] nvarchar(70) NOT NULL,
        [NewEmail] nvarchar(70) NULL,
        [PasswordHash] nvarchar(256) NULL,
        [PasswordSalt] nvarchar(128) NULL,
        [SecurityBinding] binary(32) NOT NULL,
        [Language] varchar(2) NOT NULL,
        [ExpiresAtUtc] datetimeoffset NOT NULL,
        [CurrentEmailVerifiedAtUtc] datetimeoffset NULL,
        CONSTRAINT [PK_PendingSecurityChanges] PRIMARY KEY ([OperationId]),
        CONSTRAINT [CK_PendingSecurityChanges_Purpose] CHECK (([NewEmail] IS NULL AND [PasswordHash] IS NOT NULL AND [PasswordSalt] IS NOT NULL
        AND [CurrentEmailVerifiedAtUtc] IS NULL)
    OR ([NewEmail] IS NOT NULL AND [PasswordHash] IS NULL AND [PasswordSalt] IS NULL))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203075028_AccountSecurityChanges'
)
BEGIN
    CREATE INDEX [IX_PendingSecurityChanges_ExpiresAtUtc] ON [dbo].[PendingSecurityChanges] ([ExpiresAtUtc]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203075028_AccountSecurityChanges'
)
BEGIN
    CREATE INDEX [IX_PendingSecurityChanges_PlayerId] ON [dbo].[PendingSecurityChanges] ([PlayerId]);
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203075028_AccountSecurityChanges'
)
BEGIN
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261203075028_AccountSecurityChanges', N'11.0.0');
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220060239_AccountSignInVerification'
)
BEGIN
    DROP TABLE [dbo].[TrustedDevices];
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220060239_AccountSignInVerification'
)
BEGIN
    ALTER TABLE [dbo].[Players] ADD [LastSignInVerifiedAtUtc] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [dbo].[__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220060239_AccountSignInVerification'
)
BEGIN
    INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261220060239_AccountSignInVerification', N'11.0.0');
END;

COMMIT;
GO


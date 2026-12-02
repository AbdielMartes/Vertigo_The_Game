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

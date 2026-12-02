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

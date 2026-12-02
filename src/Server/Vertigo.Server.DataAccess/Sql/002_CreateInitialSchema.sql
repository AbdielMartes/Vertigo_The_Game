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

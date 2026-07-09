using DmsSharePointApi.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace DmsSharePointApi.Migrations
{
    /// <inheritdoc />
    [DbContext(typeof(ApplicationDbContext))]
    [Migration("20260706120000_AddAuthAndCommitteeFields")]
    public partial class AddAuthAndCommitteeFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
IF COL_LENGTH('Users', 'Email') IS NULL
    ALTER TABLE [Users] ADD [Email] nvarchar(320) NULL;

IF COL_LENGTH('Users', 'Oid') IS NULL
    ALTER TABLE [Users] ADD [Oid] nvarchar(100) NULL;

IF COL_LENGTH('Users', 'Role') IS NULL
    ALTER TABLE [Users] ADD [Role] nvarchar(50) NOT NULL CONSTRAINT [DF_Users_Role] DEFAULT N'User';

IF COL_LENGTH('Committees', 'Description') IS NULL
    ALTER TABLE [Committees] ADD [Description] nvarchar(1000) NULL;

IF COL_LENGTH('Committees', 'ParentCommitteeId') IS NULL
    ALTER TABLE [Committees] ADD [ParentCommitteeId] int NULL;

IF COL_LENGTH('Committees', 'SortOrder') IS NULL
    ALTER TABLE [Committees] ADD [SortOrder] int NOT NULL CONSTRAINT [DF_Committees_SortOrder] DEFAULT 0;

IF COL_LENGTH('Committees', 'IconKey') IS NULL
    ALTER TABLE [Committees] ADD [IconKey] nvarchar(80) NULL;

IF COL_LENGTH('Committees', 'ColorHex') IS NULL
    ALTER TABLE [Committees] ADD [ColorHex] nvarchar(20) NULL;

IF COL_LENGTH('Committees', 'IsActive') IS NULL
    ALTER TABLE [Committees] ADD [IsActive] bit NOT NULL CONSTRAINT [DF_Committees_IsActive] DEFAULT CAST(1 AS bit);
""");

            migrationBuilder.Sql("""
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Users_Email' AND object_id = OBJECT_ID('Users'))
    CREATE INDEX [IX_Users_Email] ON [Users] ([Email]);

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Users_Oid' AND object_id = OBJECT_ID('Users'))
    CREATE UNIQUE INDEX [IX_Users_Oid] ON [Users] ([Oid]) WHERE [Oid] IS NOT NULL;

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Committees_ParentCommitteeId' AND object_id = OBJECT_ID('Committees'))
    CREATE INDEX [IX_Committees_ParentCommitteeId] ON [Committees] ([ParentCommitteeId]);

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Committees_Committees_ParentCommitteeId')
    ALTER TABLE [Committees] ADD CONSTRAINT [FK_Committees_Committees_ParentCommitteeId]
        FOREIGN KEY ([ParentCommitteeId]) REFERENCES [Committees] ([CommitteeId]) ON DELETE NO ACTION;
""");

            migrationBuilder.Sql("""
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Users_Committees_CommitteeId')
BEGIN
    ALTER TABLE [Users] DROP CONSTRAINT [FK_Users_Committees_CommitteeId];
END

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID('Users')
      AND name = 'CommitteeId'
      AND is_nullable = 0
)
BEGIN
    ALTER TABLE [Users] ALTER COLUMN [CommitteeId] int NULL;
END

ALTER TABLE [Users] ADD CONSTRAINT [FK_Users_Committees_CommitteeId]
    FOREIGN KEY ([CommitteeId]) REFERENCES [Committees] ([CommitteeId]) ON DELETE SET NULL;
""");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Users_Committees_CommitteeId')
    ALTER TABLE [Users] DROP CONSTRAINT [FK_Users_Committees_CommitteeId];

ALTER TABLE [Users] ADD CONSTRAINT [FK_Users_Committees_CommitteeId]
    FOREIGN KEY ([CommitteeId]) REFERENCES [Committees] ([CommitteeId]) ON DELETE CASCADE;

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = 'FK_Committees_Committees_ParentCommitteeId')
    ALTER TABLE [Committees] DROP CONSTRAINT [FK_Committees_Committees_ParentCommitteeId];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Committees_ParentCommitteeId' AND object_id = OBJECT_ID('Committees'))
    DROP INDEX [IX_Committees_ParentCommitteeId] ON [Committees];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Users_Oid' AND object_id = OBJECT_ID('Users'))
    DROP INDEX [IX_Users_Oid] ON [Users];

IF EXISTS (SELECT 1 FROM sys.indexes WHERE name = 'IX_Users_Email' AND object_id = OBJECT_ID('Users'))
    DROP INDEX [IX_Users_Email] ON [Users];

IF COL_LENGTH('Committees', 'IsActive') IS NOT NULL
    ALTER TABLE [Committees] DROP COLUMN [IsActive];

IF COL_LENGTH('Committees', 'ColorHex') IS NOT NULL
    ALTER TABLE [Committees] DROP COLUMN [ColorHex];

IF COL_LENGTH('Committees', 'IconKey') IS NOT NULL
    ALTER TABLE [Committees] DROP COLUMN [IconKey];

IF COL_LENGTH('Committees', 'SortOrder') IS NOT NULL
    ALTER TABLE [Committees] DROP COLUMN [SortOrder];

IF COL_LENGTH('Committees', 'ParentCommitteeId') IS NOT NULL
    ALTER TABLE [Committees] DROP COLUMN [ParentCommitteeId];

IF COL_LENGTH('Committees', 'Description') IS NOT NULL
    ALTER TABLE [Committees] DROP COLUMN [Description];

IF COL_LENGTH('Users', 'Role') IS NOT NULL
    ALTER TABLE [Users] DROP COLUMN [Role];

IF COL_LENGTH('Users', 'Oid') IS NOT NULL
    ALTER TABLE [Users] DROP COLUMN [Oid];

IF COL_LENGTH('Users', 'Email') IS NOT NULL
    ALTER TABLE [Users] DROP COLUMN [Email];
""");
        }
    }
}

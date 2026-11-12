using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace store_app_apis.Migrations.Telemetry
{
    public partial class AddAiTelemetryManual : Migration
    {
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Create sequence if missing
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT * FROM sys.sequences WHERE name = 'Rec_ID')
BEGIN
    CREATE SEQUENCE Rec_ID START WITH 1000;
END
" );

            // Create telemetry table if missing
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[tbl_ai_telemetry]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[tbl_ai_telemetry] (
        [Id] uniqueidentifier NOT NULL PRIMARY KEY,
        [CompanyId] nvarchar(50) NOT NULL,
        [UserId] nvarchar(100) NULL,
        [Prompt] nvarchar(4000) NOT NULL,
        [ResponseSnippet] nvarchar(2000) NOT NULL,
        [TokensEstimated] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL DEFAULT (getutcdate())
    );
END
" );

            // Create usage aggregate table if missing
            migrationBuilder.Sql(@"
IF NOT EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[tbl_ai_usage_aggregate]') AND type in (N'U'))
BEGIN
    CREATE TABLE [dbo].[tbl_ai_usage_aggregate] (
        [CompanyId] nvarchar(50) NOT NULL PRIMARY KEY,
        [TotalRequests] bigint NOT NULL DEFAULT 0,
        [TotalTokens] bigint NOT NULL DEFAULT 0,
        [LastUpdated] datetime2 NOT NULL DEFAULT (getutcdate())
    );
END
" );
        }

        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[tbl_ai_usage_aggregate]') AND type in (N'U'))
BEGIN
    DROP TABLE [dbo].[tbl_ai_usage_aggregate];
END
" );

            migrationBuilder.Sql(@"
IF EXISTS (SELECT * FROM sys.objects WHERE object_id = OBJECT_ID(N'[dbo].[tbl_ai_telemetry]') AND type in (N'U'))
BEGIN
    DROP TABLE [dbo].[tbl_ai_telemetry];
END
" );

            migrationBuilder.Sql(@"
IF EXISTS (SELECT * FROM sys.sequences WHERE name = 'Rec_ID')
BEGIN
    DROP SEQUENCE Rec_ID;
END
" );
        }
    }
}

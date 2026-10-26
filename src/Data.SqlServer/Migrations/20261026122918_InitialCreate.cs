using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YPool.Data.SqlServer.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "accounts",
                columns: table => new
                {
                    name = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    status = table.Column<short>(type: "smallint", nullable: false),
                    flags = table.Column<long>(type: "bigint", nullable: false),
                    more_flags = table.Column<int>(type: "int", nullable: false),
                    password_hash = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false, collation: "Latin1_General_100_BIN2"),
                    session_token = table.Column<string>(type: "nvarchar(72)", maxLength: 72, nullable: true, collation: "Latin1_General_100_BIN2"),
                    session_expires_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    email = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    ip = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: false, defaultValue: "0.0.0.0", collation: "Latin1_General_100_BIN2"),
                    last_access_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    avatar = table.Column<short>(type: "smallint", nullable: false),
                    games_common_sound = table.Column<int>(type: "int", nullable: false),
                    prowler_g = table.Column<int>(type: "int", nullable: false),
                    games_common_profanity = table.Column<int>(type: "int", nullable: false),
                    games_common_hidestar = table.Column<int>(type: "int", nullable: false),
                    games_common_smallwindows = table.Column<int>(type: "int", nullable: false),
                    games_common_automove = table.Column<int>(type: "int", nullable: false),
                    pool_table_color = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false, collation: "Latin1_General_100_BIN2"),
                    pool_cue_tap = table.Column<int>(type: "int", nullable: false),
                    pool_cue_max = table.Column<int>(type: "int", nullable: false),
                    pool_cue_delay = table.Column<int>(type: "int", nullable: false),
                    pool_cue_ramp = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_accounts", x => x.name);
                });

            migrationBuilder.CreateTable(
                name: "pool_bans",
                columns: table => new
                {
                    name = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ban_date = table.Column<DateTime>(type: "datetime2", nullable: false),
                    ban_type = table.Column<short>(type: "smallint", nullable: false),
                    ban_minutes = table.Column<long>(type: "bigint", nullable: false),
                    reason = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    admin = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    ip = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: false, collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pool_bans", x => x.name);
                });

            migrationBuilder.CreateTable(
                name: "pool_games",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    played_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    players = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    old_ratings = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    new_ratings = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    game_data = table.Column<byte[]>(type: "varbinary(max)", nullable: true),
                    flags = table.Column<long>(type: "bigint", nullable: false),
                    result = table.Column<byte[]>(type: "varbinary(max)", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pool_games", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "pool_rooms",
                columns: table => new
                {
                    name = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    country = table.Column<string>(type: "nvarchar(2)", maxLength: 2, nullable: false, collation: "Latin1_General_100_BIN2"),
                    label = table.Column<string>(type: "nvarchar(max)", nullable: true, collation: "Latin1_General_100_BIN2"),
                    is_public = table.Column<bool>(type: "bit", nullable: false),
                    welcome_message = table.Column<string>(type: "nvarchar(max)", nullable: false, collation: "Latin1_General_100_BIN2"),
                    occupant_count = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pool_rooms", x => new { x.name, x.country });
                });

            migrationBuilder.CreateTable(
                name: "pool_profiles",
                columns: table => new
                {
                    name = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                    rating = table.Column<int>(type: "int", nullable: false, defaultValue: 1200),
                    wins = table.Column<int>(type: "int", nullable: false),
                    losses = table.Column<int>(type: "int", nullable: false),
                    draws = table.Column<int>(type: "int", nullable: false),
                    streak = table.Column<int>(type: "int", nullable: false),
                    aborteds = table.Column<int>(type: "int", nullable: false),
                    ip = table.Column<string>(type: "nvarchar(45)", maxLength: 45, nullable: false, defaultValue: "0.0.0.0", collation: "Latin1_General_100_BIN2")
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pool_profiles", x => x.name);
                    table.ForeignKey(
                        name: "fk_pool_profiles_accounts_name",
                        column: x => x.name,
                        principalTable: "accounts",
                        principalColumn: "name",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_pool_bans_ip",
                table: "pool_bans",
                column: "ip");

            migrationBuilder.CreateIndex(
                name: "ix_pool_games_played_at",
                table: "pool_games",
                column: "played_at");

            migrationBuilder.CreateIndex(
                name: "ix_pool_profiles_ip_name",
                table: "pool_profiles",
                columns: new[] { "ip", "name" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "pool_bans");

            migrationBuilder.DropTable(
                name: "pool_games");

            migrationBuilder.DropTable(
                name: "pool_profiles");

            migrationBuilder.DropTable(
                name: "pool_rooms");

            migrationBuilder.DropTable(
                name: "accounts");
        }
    }
}

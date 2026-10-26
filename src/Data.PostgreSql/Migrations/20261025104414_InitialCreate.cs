using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace YPool.Data.PostgreSql.Migrations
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
                    name = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    status = table.Column<short>(type: "smallint", nullable: false),
                    flags = table.Column<long>(type: "bigint", nullable: false),
                    more_flags = table.Column<int>(type: "integer", nullable: false),
                    password_hash = table.Column<string>(type: "character varying(255)", maxLength: 255, nullable: false),
                    session_token = table.Column<string>(type: "character varying(72)", maxLength: 72, nullable: true),
                    session_expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    email = table.Column<string>(type: "text", nullable: false),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false, defaultValue: "0.0.0.0"),
                    last_access_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    avatar = table.Column<short>(type: "smallint", nullable: false),
                    games_common_sound = table.Column<int>(type: "integer", nullable: false),
                    prowler_g = table.Column<int>(type: "integer", nullable: false),
                    games_common_profanity = table.Column<int>(type: "integer", nullable: false),
                    games_common_hidestar = table.Column<int>(type: "integer", nullable: false),
                    games_common_smallwindows = table.Column<int>(type: "integer", nullable: false),
                    games_common_automove = table.Column<int>(type: "integer", nullable: false),
                    pool_table_color = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    pool_cue_tap = table.Column<int>(type: "integer", nullable: false),
                    pool_cue_max = table.Column<int>(type: "integer", nullable: false),
                    pool_cue_delay = table.Column<int>(type: "integer", nullable: false),
                    pool_cue_ramp = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_accounts", x => x.name);
                });

            migrationBuilder.CreateTable(
                name: "pool_bans",
                columns: table => new
                {
                    name = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ban_date = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ban_type = table.Column<short>(type: "smallint", nullable: false),
                    ban_minutes = table.Column<long>(type: "bigint", nullable: false),
                    reason = table.Column<string>(type: "text", nullable: false),
                    admin = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false)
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
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    played_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                    players = table.Column<byte[]>(type: "bytea", nullable: true),
                    old_ratings = table.Column<byte[]>(type: "bytea", nullable: true),
                    new_ratings = table.Column<byte[]>(type: "bytea", nullable: true),
                    game_data = table.Column<byte[]>(type: "bytea", nullable: true),
                    flags = table.Column<long>(type: "bigint", nullable: false),
                    result = table.Column<byte[]>(type: "bytea", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pool_games", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "pool_rooms",
                columns: table => new
                {
                    name = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    country = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    label = table.Column<string>(type: "text", nullable: true),
                    is_public = table.Column<bool>(type: "boolean", nullable: false),
                    welcome_message = table.Column<string>(type: "text", nullable: false),
                    occupant_count = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pool_rooms", x => new { x.name, x.country });
                });

            migrationBuilder.CreateTable(
                name: "pool_profiles",
                columns: table => new
                {
                    name = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    rating = table.Column<int>(type: "integer", nullable: false, defaultValue: 1200),
                    wins = table.Column<int>(type: "integer", nullable: false),
                    losses = table.Column<int>(type: "integer", nullable: false),
                    draws = table.Column<int>(type: "integer", nullable: false),
                    streak = table.Column<int>(type: "integer", nullable: false),
                    aborteds = table.Column<int>(type: "integer", nullable: false),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: false, defaultValue: "0.0.0.0")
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

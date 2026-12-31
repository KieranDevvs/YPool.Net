using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YPool.Data.SqlServer.Migrations;

/// <inheritdoc />
public partial class SignInsPerScreen : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "pool_room_logins",
            columns: table => new
            {
                name = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                room = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false, collation: "Latin1_General_100_BIN2"),
                number = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_pool_room_logins", x => new { x.name, x.room });
                table.ForeignKey(
                    name: "fk_pool_room_logins_accounts_name",
                    column: x => x.name,
                    principalTable: "accounts",
                    principalColumn: "name",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "sign_ins",
            columns: table => new
            {
                token = table.Column<string>(type: "nvarchar(72)", maxLength: 72, nullable: false, collation: "Latin1_General_100_BIN2"),
                name = table.Column<string>(type: "nvarchar(32)", maxLength: 32, nullable: false, collation: "Latin1_General_100_BIN2"),
                expires_at = table.Column<DateTime>(type: "datetime2", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_sign_ins", x => x.token);
                table.ForeignKey(
                    name: "fk_sign_ins_accounts_name",
                    column: x => x.name,
                    principalTable: "accounts",
                    principalColumn: "name",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_sign_ins_name",
            table: "sign_ins",
            column: "name");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "pool_room_logins");

        migrationBuilder.DropTable(
            name: "sign_ins");
    }
}

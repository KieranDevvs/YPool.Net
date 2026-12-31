using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YPool.Data.SqlServer.Migrations;

/// <inheritdoc />
public partial class _20261231215527_RecoveryCodes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "recovery_hash",
            table: "accounts",
            type: "nvarchar(64)",
            maxLength: 64,
            nullable: true,
            collation: "Latin1_General_100_BIN2");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "recovery_hash",
            table: "accounts");
    }
}

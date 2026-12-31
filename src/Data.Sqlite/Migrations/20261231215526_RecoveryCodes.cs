using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YPool.Data.Sqlite.Migrations;

/// <inheritdoc />
public partial class _20261231215526_RecoveryCodes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "recovery_hash",
            table: "accounts",
            type: "TEXT",
            maxLength: 64,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "recovery_hash",
            table: "accounts");
    }
}

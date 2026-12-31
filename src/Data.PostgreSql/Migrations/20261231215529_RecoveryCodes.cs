using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YPool.Data.PostgreSql.Migrations;

/// <inheritdoc />
public partial class _20261231215529_RecoveryCodes : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "recovery_hash",
            table: "accounts",
            type: "character varying(64)",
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

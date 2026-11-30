using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace YStreamUtils.Core.Data.Migrations.Sqlite;

/// <inheritdoc />
public partial class _20261128105353_Renamed_Topic_To_Event_Key_sqlite : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "Topic",
            table: "UserScripts",
            newName: "EventKey");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.RenameColumn(
            name: "EventKey",
            table: "UserScripts",
            newName: "Topic");
    }
}

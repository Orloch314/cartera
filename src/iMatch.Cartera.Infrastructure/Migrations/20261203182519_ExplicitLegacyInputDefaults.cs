using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace iMatch.Cartera.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ExplicitLegacyInputDefaults : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "InputFilesJson",
                schema: "cartera",
                table: "PreliminaryRevisions",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'null'::jsonb",
                oldClrType: typeof(string),
                oldType: "jsonb");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "InputFilesJson",
                schema: "cartera",
                table: "PreliminaryRevisions",
                type: "jsonb",
                nullable: false,
                oldClrType: typeof(string),
                oldType: "jsonb",
                oldDefaultValueSql: "'null'::jsonb");
        }
    }
}

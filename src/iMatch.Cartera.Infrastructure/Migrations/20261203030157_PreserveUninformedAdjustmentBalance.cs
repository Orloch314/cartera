using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace iMatch.Cartera.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class PreserveUninformedAdjustmentBalance : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<decimal>(
                name: "InformedOpening",
                schema: "cartera",
                table: "BalanceAdjustment",
                type: "numeric(28,8)",
                precision: 28,
                scale: 8,
                nullable: true,
                oldClrType: typeof(decimal),
                oldType: "numeric(28,8)",
                oldPrecision: 28,
                oldScale: 8);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DO $$ BEGIN
                    IF EXISTS (SELECT 1 FROM cartera."BalanceAdjustment" WHERE "InformedOpening" IS NULL) THEN
                        RAISE EXCEPTION 'No se puede revertir: existen saldos no informados; no se convertirán en cero';
                    END IF;
                END $$;
                """);
            migrationBuilder.AlterColumn<decimal>(
                name: "InformedOpening",
                schema: "cartera",
                table: "BalanceAdjustment",
                type: "numeric(28,8)",
                precision: 28,
                scale: 8,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(28,8)",
                oldPrecision: 28,
                oldScale: 8,
                oldNullable: true);
        }
    }
}

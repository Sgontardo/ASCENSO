using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Hu39MontosDevueltosEnHistorial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<Guid>(
                name: "beca_id",
                schema: "programas",
                table: "historial_desembolsos",
                type: "uuid",
                nullable: true,
                oldClrType: typeof(Guid),
                oldType: "uuid");

            migrationBuilder.AddColumn<decimal>(
                name: "monto_devuelto",
                schema: "programas",
                table: "historial_desembolsos",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            // El modelo anterior excluía todo el desembolso marcado como devuelto.
            migrationBuilder.Sql("""
                UPDATE programas.historial_desembolsos
                SET monto_devuelto = monto
                WHERE devuelto;
                """);

            migrationBuilder.DropColumn(
                name: "devuelto",
                schema: "programas",
                table: "historial_desembolsos");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "devuelto",
                schema: "programas",
                table: "historial_desembolsos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""
                UPDATE programas.historial_desembolsos
                SET devuelto = monto_devuelto > 0,
                    beca_id = COALESCE(beca_id, '00000000-0000-0000-0000-000000000000'::uuid);
                """);

            migrationBuilder.DropColumn(
                name: "monto_devuelto",
                schema: "programas",
                table: "historial_desembolsos");

            migrationBuilder.AlterColumn<Guid>(
                name: "beca_id",
                schema: "programas",
                table: "historial_desembolsos",
                type: "uuid",
                nullable: false,
                oldClrType: typeof(Guid),
                oldType: "uuid",
                oldNullable: true);
        }
    }
}

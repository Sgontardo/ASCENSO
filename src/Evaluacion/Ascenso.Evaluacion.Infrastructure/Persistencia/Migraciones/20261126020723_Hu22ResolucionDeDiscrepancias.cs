using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu22ResolucionDeDiscrepancias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "es_adicional",
                schema: "evaluacion",
                table: "evaluacion",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "fecha_limite_adicional",
                schema: "evaluacion",
                table: "evaluacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "vencimiento_notificado_en",
                schema: "evaluacion",
                table: "evaluacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_evaluacion_forma_adicional",
                schema: "evaluacion",
                table: "evaluacion",
                sql: "(es_adicional AND fecha_limite_adicional IS NOT NULL) OR (NOT es_adicional AND fecha_limite_adicional IS NULL)");

            // HU-22 RD-94: localiza las adicionales pendientes con la fecha propia vencida y sin aviso previo.
            migrationBuilder.Sql("""
                CREATE INDEX ix_evaluacion_adicional_vencimiento
                ON evaluacion.evaluacion (fecha_limite_adicional)
                WHERE es_adicional
                  AND vencimiento_notificado_en IS NULL
                  AND estado IN ('Asignada', 'EnBorrador');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("DROP INDEX IF EXISTS evaluacion.ix_evaluacion_adicional_vencimiento;");

            migrationBuilder.DropCheckConstraint(
                name: "ck_evaluacion_forma_adicional",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "es_adicional",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "fecha_limite_adicional",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "vencimiento_notificado_en",
                schema: "evaluacion",
                table: "evaluacion");
        }
    }
}

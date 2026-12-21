using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Reporteria.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu68Hu69Hu72ImpactoYFirebase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "archivo_de_reporte_institucional",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "paquete_de_auditoria",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "pdf_de_reporte_de_impacto",
                schema: "reporteria");

            migrationBuilder.AlterColumn<decimal>(
                name: "promedio",
                schema: "reporteria",
                table: "promedio_proyectado",
                type: "numeric(8,4)",
                precision: 8,
                scale: 4,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(6,2)",
                oldPrecision: 6,
                oldScale: 2);

            migrationBuilder.AddColumn<decimal>(
                name: "escala_maxima",
                schema: "reporteria",
                table: "promedio_proyectado",
                type: "numeric(8,4)",
                precision: 8,
                scale: 4,
                nullable: false,
                defaultValue: 20m);

            migrationBuilder.AddColumn<decimal>(
                name: "promedio_original",
                schema: "reporteria",
                table: "promedio_proyectado",
                type: "numeric(8,4)",
                precision: 8,
                scale: 4,
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "escala_maxima",
                schema: "reporteria",
                table: "promedio_proyectado");

            migrationBuilder.DropColumn(
                name: "promedio_original",
                schema: "reporteria",
                table: "promedio_proyectado");

            migrationBuilder.AlterColumn<decimal>(
                name: "promedio",
                schema: "reporteria",
                table: "promedio_proyectado",
                type: "numeric(6,2)",
                precision: 6,
                scale: 2,
                nullable: false,
                oldClrType: typeof(decimal),
                oldType: "numeric(8,4)",
                oldPrecision: 8,
                oldScale: 4);

            migrationBuilder.CreateTable(
                name: "archivo_de_reporte_institucional",
                schema: "reporteria",
                columns: table => new
                {
                    exportacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contenido = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_archivo_de_reporte_institucional", x => x.exportacion_id);
                });

            migrationBuilder.CreateTable(
                name: "paquete_de_auditoria",
                schema: "reporteria",
                columns: table => new
                {
                    exportacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contenido = table.Column<byte[]>(type: "bytea", nullable: false),
                    guardado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_paquete_de_auditoria", x => x.exportacion_id);
                });

            migrationBuilder.CreateTable(
                name: "pdf_de_reporte_de_impacto",
                schema: "reporteria",
                columns: table => new
                {
                    reporte_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contenido = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_pdf_de_reporte_de_impacto", x => x.reporte_id);
                });
        }
    }
}

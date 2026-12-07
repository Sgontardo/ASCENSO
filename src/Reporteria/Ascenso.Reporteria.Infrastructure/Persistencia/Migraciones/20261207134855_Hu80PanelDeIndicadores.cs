using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Reporteria.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu80PanelDeIndicadores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ciclo_id",
                schema: "reporteria",
                table: "postulacion_proyectada",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "riesgo_de_beca",
                schema: "reporteria",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    permanencia_incumplida = table.Column<bool>(type: "boolean", nullable: false),
                    compromiso_vencido = table.Column<bool>(type: "boolean", nullable: false),
                    reporte_vencido = table.Column<bool>(type: "boolean", nullable: false),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_riesgo_de_beca", x => x.beca_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_postulacion_proyectada_ciclo_id",
                schema: "reporteria",
                table: "postulacion_proyectada",
                column: "ciclo_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "riesgo_de_beca",
                schema: "reporteria");

            migrationBuilder.DropIndex(
                name: "ix_postulacion_proyectada_ciclo_id",
                schema: "reporteria",
                table: "postulacion_proyectada");

            migrationBuilder.DropColumn(
                name: "ciclo_id",
                schema: "reporteria",
                table: "postulacion_proyectada");
        }
    }
}

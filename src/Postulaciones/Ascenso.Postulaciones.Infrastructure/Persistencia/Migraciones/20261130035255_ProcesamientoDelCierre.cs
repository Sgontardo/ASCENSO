using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class ProcesamientoDelCierre : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "cierre_procesado",
                schema: "postulaciones",
                table: "ciclos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "totales_cierre",
                schema: "postulaciones",
                table: "ciclos",
                type: "jsonb",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_postulaciones_ciclo_id_estado",
                schema: "postulaciones",
                table: "postulaciones",
                columns: new[] { "ciclo_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_ciclos_cierre_pendiente",
                schema: "postulaciones",
                table: "ciclos",
                column: "cierre",
                filter: "estado = 3 AND NOT cierre_procesado");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_postulaciones_ciclo_id_estado",
                schema: "postulaciones",
                table: "postulaciones");

            migrationBuilder.DropIndex(
                name: "ix_ciclos_cierre_pendiente",
                schema: "postulaciones",
                table: "ciclos");

            migrationBuilder.DropColumn(
                name: "cierre_procesado",
                schema: "postulaciones",
                table: "ciclos");

            migrationBuilder.DropColumn(
                name: "totales_cierre",
                schema: "postulaciones",
                table: "ciclos");
        }
    }
}

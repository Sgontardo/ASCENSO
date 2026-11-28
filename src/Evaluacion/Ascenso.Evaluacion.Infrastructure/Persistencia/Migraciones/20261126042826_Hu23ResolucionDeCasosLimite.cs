using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu23ResolucionDeCasosLimite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "decisor_id",
                schema: "evaluacion",
                table: "caso_limite",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "decisor_rol",
                schema: "evaluacion",
                table: "caso_limite",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "resolucion_justificacion_general",
                schema: "evaluacion",
                table: "caso_limite",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "resolucion_justificaciones",
                schema: "evaluacion",
                table: "caso_limite",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "resolucion_seleccionadas",
                schema: "evaluacion",
                table: "caso_limite",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "resuelto_en",
                schema: "evaluacion",
                table: "caso_limite",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "decisor_id",
                schema: "evaluacion",
                table: "caso_limite");

            migrationBuilder.DropColumn(
                name: "decisor_rol",
                schema: "evaluacion",
                table: "caso_limite");

            migrationBuilder.DropColumn(
                name: "resolucion_justificacion_general",
                schema: "evaluacion",
                table: "caso_limite");

            migrationBuilder.DropColumn(
                name: "resolucion_justificaciones",
                schema: "evaluacion",
                table: "caso_limite");

            migrationBuilder.DropColumn(
                name: "resolucion_seleccionadas",
                schema: "evaluacion",
                table: "caso_limite");

            migrationBuilder.DropColumn(
                name: "resuelto_en",
                schema: "evaluacion",
                table: "caso_limite");
        }
    }
}

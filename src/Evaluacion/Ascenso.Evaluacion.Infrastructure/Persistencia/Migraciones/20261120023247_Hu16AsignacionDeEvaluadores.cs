using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu16AsignacionDeEvaluadores : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "asignada_en",
                schema: "evaluacion",
                table: "evaluacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "postulante_id",
                schema: "evaluacion",
                table: "evaluacion",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<string>(
                name: "estado_periodo",
                schema: "evaluacion",
                table: "ciclo_de_evaluacion",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "NoIniciado"); // los ciclos previos a la HU-16 no tienen asignaciones

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "fecha_de_cierre_revision",
                schema: "evaluacion",
                table: "ciclo_de_evaluacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "fecha_limite_revision",
                schema: "evaluacion",
                table: "ciclo_de_evaluacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "excepcion_evaluador_unico",
                schema: "evaluacion",
                columns: table => new
                {
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    justificacion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    coordinador_id = table.Column<Guid>(type: "uuid", nullable: false),
                    autorizada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_excepcion_evaluador_unico", x => new { x.ciclo_id, x.postulacion_id });
                    table.ForeignKey(
                        name: "fk_excepcion_evaluador_unico_ciclo_de_evaluacion_ciclo_id",
                        column: x => x.ciclo_id,
                        principalSchema: "evaluacion",
                        principalTable: "ciclo_de_evaluacion",
                        principalColumn: "ciclo_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_evaluacion_ciclo_id_postulante_id",
                schema: "evaluacion",
                table: "evaluacion",
                columns: new[] { "ciclo_id", "postulante_id" });

            migrationBuilder.CreateIndex(
                name: "ix_evaluacion_postulacion_id_evaluador_id",
                schema: "evaluacion",
                table: "evaluacion",
                columns: new[] { "postulacion_id", "evaluador_id" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "excepcion_evaluador_unico",
                schema: "evaluacion");

            migrationBuilder.DropIndex(
                name: "ix_evaluacion_ciclo_id_postulante_id",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropIndex(
                name: "ix_evaluacion_postulacion_id_evaluador_id",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "asignada_en",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "postulante_id",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "estado_periodo",
                schema: "evaluacion",
                table: "ciclo_de_evaluacion");

            migrationBuilder.DropColumn(
                name: "fecha_de_cierre_revision",
                schema: "evaluacion",
                table: "ciclo_de_evaluacion");

            migrationBuilder.DropColumn(
                name: "fecha_limite_revision",
                schema: "evaluacion",
                table: "ciclo_de_evaluacion");
        }
    }
}

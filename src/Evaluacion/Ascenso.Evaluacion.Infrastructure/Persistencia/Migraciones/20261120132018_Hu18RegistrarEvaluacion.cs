using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu18RegistrarEvaluacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "borrador_guardado_en",
                schema: "evaluacion",
                table: "evaluacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "enviada_en",
                schema: "evaluacion",
                table: "evaluacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "puntaje",
                schema: "evaluacion",
                table: "evaluacion",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "nota_de_criterio",
                schema: "evaluacion",
                columns: table => new
                {
                    criterio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evaluacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    puntuacion = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    comentario = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_nota_de_criterio", x => new { x.evaluacion_id, x.criterio_id });
                    table.ForeignKey(
                        name: "fk_nota_de_criterio_evaluacion_evaluacion_id",
                        column: x => x.evaluacion_id,
                        principalSchema: "evaluacion",
                        principalTable: "evaluacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "nota_de_criterio",
                schema: "evaluacion");

            migrationBuilder.DropColumn(
                name: "borrador_guardado_en",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "enviada_en",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "puntaje",
                schema: "evaluacion",
                table: "evaluacion");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu15Rubrica : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ciclo_de_evaluacion",
                schema: "evaluacion",
                columns: table => new
                {
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    apertura_del_ciclo = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ciclo_de_evaluacion", x => x.ciclo_id);
                });

            migrationBuilder.CreateTable(
                name: "rubrica",
                schema: "evaluacion",
                columns: table => new
                {
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    umbral_discrepancia = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    puntaje_minimo = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_rubrica", x => x.ciclo_id);
                    table.ForeignKey(
                        name: "fk_rubrica_ciclo_de_evaluacion_ciclo_id",
                        column: x => x.ciclo_id,
                        principalSchema: "evaluacion",
                        principalTable: "ciclo_de_evaluacion",
                        principalColumn: "ciclo_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "criterio",
                schema: "evaluacion",
                columns: table => new
                {
                    criterio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    orden = table.Column<int>(type: "integer", nullable: false),
                    nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    descripcion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    peso = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    rango_min = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    rango_max = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_criterio", x => new { x.ciclo_id, x.criterio_id });
                    table.ForeignKey(
                        name: "fk_criterio_rubrica_ciclo_id",
                        column: x => x.ciclo_id,
                        principalSchema: "evaluacion",
                        principalTable: "rubrica",
                        principalColumn: "ciclo_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_ciclo_de_evaluacion_programa_id_apertura_del_ciclo",
                schema: "evaluacion",
                table: "ciclo_de_evaluacion",
                columns: new[] { "programa_id", "apertura_del_ciclo" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "criterio",
                schema: "evaluacion");

            migrationBuilder.DropTable(
                name: "rubrica",
                schema: "evaluacion");

            migrationBuilder.DropTable(
                name: "ciclo_de_evaluacion",
                schema: "evaluacion");
        }
    }
}

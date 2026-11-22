using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu20RankingYConsolidacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ranking",
                schema: "evaluacion",
                columns: table => new
                {
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    cupo_del_ciclo = table.Column<int>(type: "integer", nullable: false),
                    presupuesto_disponible = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    ultima_posicion_dentro = table.Column<int>(type: "integer", nullable: false),
                    cupo_usado = table.Column<int>(type: "integer", nullable: false),
                    presupuesto_usado = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    puntaje_minimo_aplicado = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    alerta = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    vigencia_lista_de_espera = table.Column<DateOnly>(type: "date", nullable: true),
                    consolidado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    emitido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ranking", x => x.ciclo_id);
                });

            migrationBuilder.CreateTable(
                name: "caso_limite",
                schema: "evaluacion",
                columns: table => new
                {
                    caso_limite_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    postulaciones_involucradas = table.Column<string>(type: "jsonb", nullable: false),
                    cupos_en_disputa = table.Column<int>(type: "integer", nullable: true),
                    presupuesto_restante = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: true),
                    resuelto = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_caso_limite", x => new { x.ciclo_id, x.caso_limite_id });
                    table.ForeignKey(
                        name: "fk_caso_limite_ranking_ciclo_id",
                        column: x => x.ciclo_id,
                        principalSchema: "evaluacion",
                        principalTable: "ranking",
                        principalColumn: "ciclo_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "posicion_en_ranking",
                schema: "evaluacion",
                columns: table => new
                {
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    posicion = table.Column<int>(type: "integer", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_del_postulante = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    recibida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    puntaje_consolidado = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: false),
                    monto_estimado = table.Column<decimal>(type: "numeric(12,2)", precision: 12, scale: 2, nullable: false),
                    discrepancia_diferencia = table.Column<decimal>(type: "numeric(5,2)", precision: 5, scale: 2, nullable: true),
                    discrepancia_resuelta = table.Column<bool>(type: "boolean", nullable: true),
                    discrepancia_forma = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    discrepancia_justificacion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    ubicacion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_posicion_en_ranking", x => new { x.ciclo_id, x.postulacion_id });
                    table.ForeignKey(
                        name: "fk_posicion_en_ranking_ranking_ciclo_id",
                        column: x => x.ciclo_id,
                        principalSchema: "evaluacion",
                        principalTable: "ranking",
                        principalColumn: "ciclo_id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "caso_limite",
                schema: "evaluacion");

            migrationBuilder.DropTable(
                name: "posicion_en_ranking",
                schema: "evaluacion");

            migrationBuilder.DropTable(
                name: "ranking",
                schema: "evaluacion");
        }
    }
}

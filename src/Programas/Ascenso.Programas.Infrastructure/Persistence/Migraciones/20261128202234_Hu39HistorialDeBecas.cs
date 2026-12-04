using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones
{
    /// <inheritdoc />
    public partial class Hu39HistorialDeBecas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "historial_becas",
                schema: "programas",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    identificacion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cobertura = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    es_completa = table.Column<bool>(type: "boolean", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    monto_por_periodo = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    motivo = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    otorgada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actualizada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_historial_becas", x => x.beca_id);
                });

            migrationBuilder.CreateTable(
                name: "historial_desembolsos",
                schema: "programas",
                columns: table => new
                {
                    desembolso_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    devuelto = table.Column<bool>(type: "boolean", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_historial_desembolsos", x => x.desembolso_id);
                });

            migrationBuilder.CreateTable(
                name: "historial_postulaciones",
                schema: "programas",
                columns: table => new
                {
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    identificacion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    motivo = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    recibida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actualizada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_historial_postulaciones", x => x.postulacion_id);
                });

            migrationBuilder.CreateTable(
                name: "historial_reportes",
                schema: "programas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resultado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_historial_reportes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_historial_becas_identificacion",
                schema: "programas",
                table: "historial_becas",
                column: "identificacion");

            migrationBuilder.CreateIndex(
                name: "ix_historial_becas_postulante_id",
                schema: "programas",
                table: "historial_becas",
                column: "postulante_id");

            migrationBuilder.CreateIndex(
                name: "ix_historial_becas_programa_id_periodo_academico_id",
                schema: "programas",
                table: "historial_becas",
                columns: new[] { "programa_id", "periodo_academico_id" });

            migrationBuilder.CreateIndex(
                name: "ix_historial_desembolsos_beca_id",
                schema: "programas",
                table: "historial_desembolsos",
                column: "beca_id");

            migrationBuilder.CreateIndex(
                name: "ix_historial_postulaciones_identificacion",
                schema: "programas",
                table: "historial_postulaciones",
                column: "identificacion");

            migrationBuilder.CreateIndex(
                name: "ix_historial_postulaciones_programa_id_periodo_academico_id",
                schema: "programas",
                table: "historial_postulaciones",
                columns: new[] { "programa_id", "periodo_academico_id" });

            migrationBuilder.CreateIndex(
                name: "ix_historial_reportes_beca_id",
                schema: "programas",
                table: "historial_reportes",
                column: "beca_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "historial_becas",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "historial_desembolsos",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "historial_postulaciones",
                schema: "programas");

            migrationBuilder.DropTable(
                name: "historial_reportes",
                schema: "programas");
        }
    }
}

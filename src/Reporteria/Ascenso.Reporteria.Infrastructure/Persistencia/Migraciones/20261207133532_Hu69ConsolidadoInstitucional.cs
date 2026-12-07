using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Reporteria.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu69ConsolidadoInstitucional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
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
                name: "exportacion_de_reporte",
                schema: "reporteria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    solicitante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: true),
                    carrera_id = table.Column<Guid>(type: "uuid", nullable: true),
                    agrupar = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    formato = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    en_segundo_plano = table.Column<bool>(type: "boolean", nullable: false),
                    solicitada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    terminada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_exportacion_de_reporte", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "postulacion_proyectada",
                schema: "reporteria",
                columns: table => new
                {
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: true),
                    carrera_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estado = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    fecha = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_postulacion_proyectada", x => x.postulacion_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_exportacion_de_reporte_estado_en_segundo_plano",
                schema: "reporteria",
                table: "exportacion_de_reporte",
                columns: new[] { "estado", "en_segundo_plano" });

            migrationBuilder.CreateIndex(
                name: "ix_postulacion_proyectada_programa_id_fecha",
                schema: "reporteria",
                table: "postulacion_proyectada",
                columns: new[] { "programa_id", "fecha" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "archivo_de_reporte_institucional",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "exportacion_de_reporte",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "postulacion_proyectada",
                schema: "reporteria");
        }
    }
}

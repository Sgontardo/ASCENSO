using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Reporteria.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu68ReporteDeImpacto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "nombre",
                schema: "reporteria",
                table: "becario_proyectado",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "renovada_en",
                schema: "reporteria",
                table: "beca_proyectada",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "periodo_academico_id",
                schema: "reporteria",
                table: "aporte_proyectado",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ejecucion_programada",
                schema: "reporteria",
                columns: table => new
                {
                    programacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    terminada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_ejecucion_programada", x => new { x.programacion_id, x.periodo });
                });

            migrationBuilder.CreateTable(
                name: "enlace_de_reporte_de_impacto",
                schema: "reporteria",
                columns: table => new
                {
                    hash_del_token = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    reporte_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vence_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_enlace_de_reporte_de_impacto", x => x.hash_del_token);
                });

            migrationBuilder.CreateTable(
                name: "nombre_proyectado",
                schema: "reporteria",
                columns: table => new
                {
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_nombre_proyectado", x => new { x.tipo, x.id });
                });

            migrationBuilder.CreateTable(
                name: "oferta_proyectada",
                schema: "reporteria",
                columns: table => new
                {
                    oferta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    carrera_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_oferta_proyectada", x => x.oferta_id);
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

            migrationBuilder.CreateTable(
                name: "programacion_de_reporte_de_impacto",
                schema: "reporteria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    donante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_del_donante = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    correo = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    activa = table.Column<bool>(type: "boolean", nullable: false),
                    creada_por = table.Column<Guid>(type: "uuid", nullable: false),
                    creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    programas = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_programacion_de_reporte_de_impacto", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "promedio_proyectado",
                schema: "reporteria",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    promedio = table.Column<decimal>(type: "numeric(6,2)", precision: 6, scale: 2, nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_promedio_proyectado", x => new { x.beca_id, x.periodo });
                });

            migrationBuilder.CreateTable(
                name: "reporte_de_impacto",
                schema: "reporteria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    donante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre_del_donante = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    periodo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    desde = table.Column<DateOnly>(type: "date", nullable: false),
                    hasta = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_de_corte = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    contenido = table.Column<string>(type: "jsonb", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    generado_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    programacion_id = table.Column<Guid>(type: "uuid", nullable: true),
                    enviado_a = table.Column<string>(type: "character varying(320)", maxLength: 320, nullable: true),
                    enviado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    aviso = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    programas = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reporte_de_impacto", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_aporte_proyectado_donante_id",
                schema: "reporteria",
                table: "aporte_proyectado",
                column: "donante_id");

            migrationBuilder.CreateIndex(
                name: "ix_ejecucion_programada_estado",
                schema: "reporteria",
                table: "ejecucion_programada",
                column: "estado");

            migrationBuilder.CreateIndex(
                name: "ix_enlace_de_reporte_de_impacto_reporte_id",
                schema: "reporteria",
                table: "enlace_de_reporte_de_impacto",
                column: "reporte_id");

            migrationBuilder.CreateIndex(
                name: "ix_programacion_de_reporte_de_impacto_donante_id_activa",
                schema: "reporteria",
                table: "programacion_de_reporte_de_impacto",
                columns: new[] { "donante_id", "activa" });

            migrationBuilder.CreateIndex(
                name: "ix_reporte_de_impacto_donante_id_fecha_de_corte",
                schema: "reporteria",
                table: "reporte_de_impacto",
                columns: new[] { "donante_id", "fecha_de_corte" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ejecucion_programada",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "enlace_de_reporte_de_impacto",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "nombre_proyectado",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "oferta_proyectada",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "pdf_de_reporte_de_impacto",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "programacion_de_reporte_de_impacto",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "promedio_proyectado",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "reporte_de_impacto",
                schema: "reporteria");

            migrationBuilder.DropIndex(
                name: "ix_aporte_proyectado_donante_id",
                schema: "reporteria",
                table: "aporte_proyectado");

            migrationBuilder.DropColumn(
                name: "nombre",
                schema: "reporteria",
                table: "becario_proyectado");

            migrationBuilder.DropColumn(
                name: "renovada_en",
                schema: "reporteria",
                table: "beca_proyectada");

            migrationBuilder.DropColumn(
                name: "periodo_academico_id",
                schema: "reporteria",
                table: "aporte_proyectado");
        }
    }
}

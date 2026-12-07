using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "becas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    oferta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    persona_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_actual = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    monto_aprobado_del_periodo = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    moneda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    duracion_en_periodos = table.Column<int>(type: "integer", nullable: false),
                    compromiso_exigido = table.Column<bool>(type: "boolean", nullable: false),
                    compromiso_aprobado = table.Column<bool>(type: "boolean", nullable: false),
                    estado = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    periodos_cubiertos = table.Column<int>(type: "integer", nullable: false),
                    version_de_estado = table.Column<long>(type: "bigint", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_becas", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "bitacora",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    agregado_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_de_evento = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_rol = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    justificacion = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    datos = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bitacora", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "eventos_procesados",
                columns: table => new
                {
                    manejador = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    procesado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_eventos_procesados", x => new { x.manejador, x.evento_id });
                });

            migrationBuilder.CreateTable(
                name: "outbox_mensajes",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    origen = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    correlacion = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    contenido = table.Column<string>(type: "jsonb", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    procesado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    ultimo_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox_mensajes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_becas_becario_id",
                table: "becas",
                column: "becario_id");

            migrationBuilder.CreateIndex(
                name: "ix_becas_oferta_id",
                table: "becas",
                column: "oferta_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_agregado_id",
                table: "bitacora",
                column: "agregado_id");

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_evento_id",
                table: "bitacora",
                column: "evento_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_outbox_pendientes",
                table: "outbox_mensajes",
                columns: new[] { "procesado_en", "creado_en" });

            migrationBuilder.Sql("""
                CREATE OR REPLACE FUNCTION impedir_modificacion_bitacora()
                RETURNS trigger AS $$
                BEGIN
                    RAISE EXCEPTION 'La tabla bitacora es inmutable: no se permite % sobre registros de auditoría.', TG_OP
                        USING ERRCODE = '55000';
                END;
                $$ LANGUAGE plpgsql;

                CREATE TRIGGER trg_bitacora_inmutable
                BEFORE UPDATE OR DELETE ON bitacora
                FOR EACH ROW
                EXECUTE FUNCTION impedir_modificacion_bitacora();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER IF EXISTS trg_bitacora_inmutable ON bitacora;
                DROP FUNCTION IF EXISTS impedir_modificacion_bitacora();
                """);

            migrationBuilder.DropTable(
                name: "becas");

            migrationBuilder.DropTable(
                name: "bitacora");

            migrationBuilder.DropTable(
                name: "eventos_procesados");

            migrationBuilder.DropTable(
                name: "outbox_mensajes");
        }
    }
}

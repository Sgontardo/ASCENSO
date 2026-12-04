using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Postulaciones.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "postulaciones");

            migrationBuilder.CreateTable(
                name: "bitacora",
                schema: "postulaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    evento = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    entidad = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    entidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    datos_json = table.Column<string>(type: "jsonb", nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bitacora", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "eventos_procesados",
                schema: "postulaciones",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    procesado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_eventos_procesados", x => x.evento_id);
                });

            migrationBuilder.CreateTable(
                name: "outbox",
                schema: "postulaciones",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    version = table.Column<int>(type: "integer", nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    persona_id = table.Column<Guid>(type: "uuid", nullable: true),
                    datos_json = table.Column<string>(type: "jsonb", nullable: false),
                    procesado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox", x => x.evento_id);
                });

            migrationBuilder.CreateTable(
                name: "postulantes",
                schema: "postulaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    tipo_identificacion = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    numero_identificacion = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    correo = table.Column<string>(type: "character varying(256)", maxLength: 256, nullable: false),
                    telefono = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    direccion = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    universidad_id = table.Column<Guid>(type: "uuid", nullable: false),
                    carrera_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    condicion_academica = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: false),
                    ingreso_familiar_cifrado = table.Column<string>(type: "text", nullable: false),
                    integrantes_cifrado = table.Column<string>(type: "text", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actualizado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_postulantes", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_outbox_procesado_en",
                schema: "postulaciones",
                table: "outbox",
                column: "procesado_en");

            migrationBuilder.CreateIndex(
                name: "ux_postulantes_cuenta_id",
                schema: "postulaciones",
                table: "postulantes",
                column: "cuenta_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_postulantes_identificacion",
                schema: "postulaciones",
                table: "postulantes",
                columns: new[] { "tipo_identificacion", "numero_identificacion" },
                unique: true);

            // Bitácora de solo inserción (RN-03, D-A1-05): se rechaza cualquier UPDATE, DELETE o TRUNCATE.
            migrationBuilder.Sql(@"
CREATE FUNCTION postulaciones.bitacora_solo_insercion() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'La bitácora es de solo inserción: no se permite % sobre sus registros.', TG_OP
        USING ERRCODE = 'insufficient_privilege';
END;
$$;

CREATE TRIGGER bitacora_sin_modificaciones
    BEFORE UPDATE OR DELETE ON postulaciones.bitacora
    FOR EACH ROW EXECUTE FUNCTION postulaciones.bitacora_solo_insercion();

CREATE TRIGGER bitacora_sin_truncate
    BEFORE TRUNCATE ON postulaciones.bitacora
    FOR EACH STATEMENT EXECUTE FUNCTION postulaciones.bitacora_solo_insercion();
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS bitacora_sin_truncate ON postulaciones.bitacora;
DROP TRIGGER IF EXISTS bitacora_sin_modificaciones ON postulaciones.bitacora;
DROP FUNCTION IF EXISTS postulaciones.bitacora_solo_insercion();
");
            migrationBuilder.DropTable(
                name: "bitacora",
                schema: "postulaciones");

            migrationBuilder.DropTable(
                name: "eventos_procesados",
                schema: "postulaciones");

            migrationBuilder.DropTable(
                name: "outbox",
                schema: "postulaciones");

            migrationBuilder.DropTable(
                name: "postulantes",
                schema: "postulaciones");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Desembolsos.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "desembolsos");

            migrationBuilder.CreateTable(
                name: "bitacora",
                schema: "desembolsos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento = table.Column<string>(type: "text", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_rol = table.Column<string>(type: "text", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    datos_json = table.Column<string>(type: "jsonb", nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    correlacion_id = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bitacora", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "datos_de_pago",
                schema: "desembolsos",
                columns: table => new
                {
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    banco = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    tipo_de_cuenta = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    numero_cifrado = table.Column<string>(type: "text", nullable: false),
                    ultimos_cuatro = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    titular_nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    titular_identificacion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    titular_tercero_confirmado = table.Column<bool>(type: "boolean", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_datos_de_pago", x => x.becario_id);
                });

            migrationBuilder.CreateTable(
                name: "eventos_procesados",
                schema: "desembolsos",
                columns: table => new
                {
                    manejador = table.Column<string>(type: "text", nullable: false),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    procesado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_eventos_procesados", x => new { x.manejador, x.evento_id });
                });

            migrationBuilder.CreateTable(
                name: "outbox",
                schema: "desembolsos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_evento = table.Column<string>(type: "text", nullable: false),
                    payload_json = table.Column<string>(type: "jsonb", nullable: false),
                    creado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    procesado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    ultimo_error = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "reglas_de_cuenta_por_banco",
                schema: "desembolsos",
                columns: table => new
                {
                    banco = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    longitud = table.Column<int>(type: "integer", nullable: false),
                    patron_regex = table.Column<string>(type: "text", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reglas_de_cuenta_por_banco", x => x.banco);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_ocurrido_en",
                schema: "desembolsos",
                table: "bitacora",
                column: "ocurrido_en");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_procesado_en",
                schema: "desembolsos",
                table: "outbox",
                column: "procesado_en");

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION desembolsos.rechazar_cambios_bitacora() RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION 'La bitácora es de solo inserción: no se permite % sobre desembolsos.bitacora.', TG_OP;
END;
$$ LANGUAGE plpgsql;

CREATE TRIGGER trg_bitacora_inmutable
BEFORE UPDATE OR DELETE ON desembolsos.bitacora
FOR EACH ROW EXECUTE FUNCTION desembolsos.rechazar_cambios_bitacora();

CREATE TRIGGER trg_bitacora_sin_truncate
BEFORE TRUNCATE ON desembolsos.bitacora
FOR EACH STATEMENT EXECUTE FUNCTION desembolsos.rechazar_cambios_bitacora();");

            // Dato de ejemplo para desarrollo; las reglas reales de cada banco las define la Fundación.
            migrationBuilder.InsertData(
                schema: "desembolsos",
                table: "reglas_de_cuenta_por_banco",
                columns: new[] { "banco", "longitud", "patron_regex" },
                values: new object[] { "Banco Uno", 20, null });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_bitacora_sin_truncate ON desembolsos.bitacora;
DROP TRIGGER IF EXISTS trg_bitacora_inmutable ON desembolsos.bitacora;
DROP FUNCTION IF EXISTS desembolsos.rechazar_cambios_bitacora();");

            migrationBuilder.DropTable(
                name: "bitacora",
                schema: "desembolsos");

            migrationBuilder.DropTable(
                name: "datos_de_pago",
                schema: "desembolsos");

            migrationBuilder.DropTable(
                name: "eventos_procesados",
                schema: "desembolsos");

            migrationBuilder.DropTable(
                name: "outbox",
                schema: "desembolsos");

            migrationBuilder.DropTable(
                name: "reglas_de_cuenta_por_banco",
                schema: "desembolsos");
        }
    }
}

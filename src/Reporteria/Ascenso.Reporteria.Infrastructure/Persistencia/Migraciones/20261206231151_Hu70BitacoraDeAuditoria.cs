using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Ascenso.Reporteria.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu70BitacoraDeAuditoria : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bitacora",
                schema: "reporteria");

            migrationBuilder.CreateTable(
                name: "registro_de_bitacora",
                schema: "reporteria",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    secuencia = table.Column<long>(type: "bigint", nullable: false),
                    clave_de_idempotencia = table.Column<Guid>(type: "uuid", nullable: false),
                    origen = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    actor_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    actor_usuario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    actor_rol = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    accion = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    entidad_tipo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    entidad_id = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    persona_afectada_id = table.Column<Guid>(type: "uuid", nullable: true),
                    estado_anterior = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    estado_nuevo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    justificacion = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    datos = table.Column<string>(type: "text", nullable: false),
                    correlacion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    hash_anterior = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false),
                    hash = table.Column<string>(type: "character(64)", fixedLength: true, maxLength: 64, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_registro_de_bitacora", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_registro_de_bitacora_accion",
                schema: "reporteria",
                table: "registro_de_bitacora",
                column: "accion");

            migrationBuilder.CreateIndex(
                name: "ix_registro_de_bitacora_actor_usuario_id",
                schema: "reporteria",
                table: "registro_de_bitacora",
                column: "actor_usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_de_bitacora_clave_de_idempotencia",
                schema: "reporteria",
                table: "registro_de_bitacora",
                column: "clave_de_idempotencia",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_registro_de_bitacora_entidad_tipo_entidad_id",
                schema: "reporteria",
                table: "registro_de_bitacora",
                columns: new[] { "entidad_tipo", "entidad_id" });

            migrationBuilder.CreateIndex(
                name: "ix_registro_de_bitacora_persona_afectada_id",
                schema: "reporteria",
                table: "registro_de_bitacora",
                column: "persona_afectada_id");

            migrationBuilder.CreateIndex(
                name: "ix_registro_de_bitacora_programa_id_ocurrido_en",
                schema: "reporteria",
                table: "registro_de_bitacora",
                columns: new[] { "programa_id", "ocurrido_en" });

            migrationBuilder.CreateIndex(
                name: "ix_registro_de_bitacora_secuencia",
                schema: "reporteria",
                table: "registro_de_bitacora",
                column: "secuencia",
                unique: true);

            // HU-70 (I-B1, CA-70.3): la base rechaza cualquier UPDATE, DELETE o TRUNCATE de la bitácora, venga de donde venga.
            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION reporteria.impedir_alteracion_de_bitacora() RETURNS trigger LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'La bitácora de auditoría no se puede alterar (%)', TG_OP USING ERRCODE = 'insufficient_privilege';
END
$$;

CREATE TRIGGER registro_de_bitacora_inmutable
    BEFORE UPDATE OR DELETE ON reporteria.registro_de_bitacora
    FOR EACH ROW EXECUTE FUNCTION reporteria.impedir_alteracion_de_bitacora();

CREATE TRIGGER registro_de_bitacora_sin_truncate
    BEFORE TRUNCATE ON reporteria.registro_de_bitacora
    FOR EACH STATEMENT EXECUTE FUNCTION reporteria.impedir_alteracion_de_bitacora();

REVOKE UPDATE, DELETE, TRUNCATE ON reporteria.registro_de_bitacora FROM PUBLIC;
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS registro_de_bitacora_sin_truncate ON reporteria.registro_de_bitacora;
DROP TRIGGER IF EXISTS registro_de_bitacora_inmutable ON reporteria.registro_de_bitacora;
DROP FUNCTION IF EXISTS reporteria.impedir_alteracion_de_bitacora();
");

            migrationBuilder.DropTable(
                name: "registro_de_bitacora",
                schema: "reporteria");

            migrationBuilder.CreateTable(
                name: "bitacora",
                schema: "reporteria",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_rol = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    agregado = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    correlacion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    datos = table.Column<string>(type: "jsonb", nullable: false),
                    evento = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bitacora", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_evento_id",
                schema: "reporteria",
                table: "bitacora",
                column: "evento_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_ocurrido_en",
                schema: "reporteria",
                table: "bitacora",
                column: "ocurrido_en");
        }
    }
}

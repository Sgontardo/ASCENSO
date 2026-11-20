using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "evaluacion");

            migrationBuilder.CreateTable(
                name: "bitacora",
                schema: "evaluacion",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    agregado = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_rol = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    datos = table.Column<string>(type: "jsonb", nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    registrado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    correlacion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_bitacora", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "comite_evaluador",
                schema: "evaluacion",
                columns: table => new
                {
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    jefatura_id = table.Column<Guid>(type: "uuid", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_comite_evaluador", x => x.programa_id);
                });

            migrationBuilder.CreateTable(
                name: "evaluacion",
                schema: "evaluacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ciclo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulacion_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evaluador_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    motivo_de_anulacion = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    anulada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evaluacion", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "eventos_procesados",
                schema: "evaluacion",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    manejador = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    procesado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_eventos_procesados", x => new { x.evento_id, x.manejador });
                });

            migrationBuilder.CreateTable(
                name: "outbox",
                schema: "evaluacion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    contenido = table.Column<string>(type: "jsonb", nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    procesado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    ultimo_error = table.Column<string>(type: "text", nullable: true),
                    correlacion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_outbox", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "miembro_del_comite",
                schema: "evaluacion",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    esta_activo = table.Column<bool>(type: "boolean", nullable: false),
                    incorporado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    desactivado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_miembro_del_comite", x => new { x.programa_id, x.usuario_id });
                    table.ForeignKey(
                        name: "fk_miembro_del_comite_comite_evaluador_programa_id",
                        column: x => x.programa_id,
                        principalSchema: "evaluacion",
                        principalTable: "comite_evaluador",
                        principalColumn: "programa_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_evento_id",
                schema: "evaluacion",
                table: "bitacora",
                column: "evento_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_programa_id_ocurrido_en",
                schema: "evaluacion",
                table: "bitacora",
                columns: new[] { "programa_id", "ocurrido_en" });

            migrationBuilder.CreateIndex(
                name: "ix_evaluacion_evaluador_id_programa_id_estado",
                schema: "evaluacion",
                table: "evaluacion",
                columns: new[] { "evaluador_id", "programa_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_evaluacion_programa_id_estado",
                schema: "evaluacion",
                table: "evaluacion",
                columns: new[] { "programa_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_miembro_del_comite_usuario_id",
                schema: "evaluacion",
                table: "miembro_del_comite",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_outbox_procesado_en_ocurrido_en",
                schema: "evaluacion",
                table: "outbox",
                columns: new[] { "procesado_en", "ocurrido_en" });
            // Bitácora de solo inserción (RN-03, RF-35, D-A2-03): se rechaza cualquier UPDATE o DELETE.
            migrationBuilder.Sql(@"
CREATE FUNCTION evaluacion.bitacora_solo_insercion() RETURNS trigger
LANGUAGE plpgsql AS $$
BEGIN
    RAISE EXCEPTION 'La bitácora es de solo inserción: no se permite % sobre sus registros.', TG_OP
        USING ERRCODE = 'insufficient_privilege';
END;
$$;

CREATE TRIGGER bitacora_sin_modificaciones
    BEFORE UPDATE OR DELETE ON evaluacion.bitacora
    FOR EACH ROW EXECUTE FUNCTION evaluacion.bitacora_solo_insercion();

CREATE TRIGGER bitacora_sin_truncate
    BEFORE TRUNCATE ON evaluacion.bitacora
    FOR EACH STATEMENT EXECUTE FUNCTION evaluacion.bitacora_solo_insercion();
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS bitacora_sin_truncate ON evaluacion.bitacora;
DROP TRIGGER IF EXISTS bitacora_sin_modificaciones ON evaluacion.bitacora;
DROP FUNCTION IF EXISTS evaluacion.bitacora_solo_insercion();
");

            migrationBuilder.DropTable(
                name: "bitacora",
                schema: "evaluacion");

            migrationBuilder.DropTable(
                name: "evaluacion",
                schema: "evaluacion");

            migrationBuilder.DropTable(
                name: "eventos_procesados",
                schema: "evaluacion");

            migrationBuilder.DropTable(
                name: "miembro_del_comite",
                schema: "evaluacion");

            migrationBuilder.DropTable(
                name: "outbox",
                schema: "evaluacion");

            migrationBuilder.DropTable(
                name: "comite_evaluador",
                schema: "evaluacion");
        }
    }
}

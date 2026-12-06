using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Ascenso.Administracion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "administracion");

            migrationBuilder.CreateTable(
                name: "bitacora",
                schema: "administracion",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityAlwaysColumn),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    agregado = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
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
                name: "calendario_academico",
                schema: "administracion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    aviso_de_periodo_faltante_enviado_para = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_calendario_academico", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "eventos_recibidos",
                schema: "administracion",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    origen = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    correlacion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    contenido = table.Column<string>(type: "jsonb", nullable: false),
                    recibido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    procesado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_eventos_recibidos", x => x.evento_id);
                });

            migrationBuilder.CreateTable(
                name: "outbox",
                schema: "administracion",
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
                name: "periodo_academico",
                schema: "administracion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    codigo = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    fecha_inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    fecha_fin = table.Column<DateOnly>(type: "date", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    calendario_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_periodo_academico", x => x.id);
                    table.ForeignKey(
                        name: "fk_periodo_academico_calendario_academico_calendario_id",
                        column: x => x.calendario_id,
                        principalSchema: "administracion",
                        principalTable: "calendario_academico",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_evento_id",
                schema: "administracion",
                table: "bitacora",
                column: "evento_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_bitacora_ocurrido_en",
                schema: "administracion",
                table: "bitacora",
                column: "ocurrido_en");

            migrationBuilder.CreateIndex(
                name: "ix_eventos_recibidos_procesado_en_recibido_en",
                schema: "administracion",
                table: "eventos_recibidos",
                columns: new[] { "procesado_en", "recibido_en" });

            migrationBuilder.CreateIndex(
                name: "ix_outbox_procesado_en_ocurrido_en",
                schema: "administracion",
                table: "outbox",
                columns: new[] { "procesado_en", "ocurrido_en" });

            migrationBuilder.CreateIndex(
                name: "ix_periodo_academico_calendario_id",
                schema: "administracion",
                table: "periodo_academico",
                column: "calendario_id");

            migrationBuilder.CreateIndex(
                name: "ix_periodo_academico_codigo",
                schema: "administracion",
                table: "periodo_academico",
                column: "codigo",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "bitacora",
                schema: "administracion");

            migrationBuilder.DropTable(
                name: "eventos_recibidos",
                schema: "administracion");

            migrationBuilder.DropTable(
                name: "outbox",
                schema: "administracion");

            migrationBuilder.DropTable(
                name: "periodo_academico",
                schema: "administracion");

            migrationBuilder.DropTable(
                name: "calendario_academico",
                schema: "administracion");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Comunicaciones.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu65Hu66Consultas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "dias_sin_respuesta",
                schema: "comunicaciones",
                table: "politica_de_comunicacion",
                type: "integer",
                nullable: false,
                defaultValue: 2); // las políticas existentes toman el valor por defecto (2 días hábiles)

            migrationBuilder.CreateTable(
                name: "adjunto_de_consulta",
                schema: "comunicaciones",
                columns: table => new
                {
                    adjunto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    consulta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contenido = table.Column<byte[]>(type: "bytea", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_adjunto_de_consulta", x => x.adjunto_id);
                });

            migrationBuilder.CreateTable(
                name: "alterno_conocido",
                schema: "comunicaciones",
                columns: table => new
                {
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    alterno_id = table.Column<Guid>(type: "uuid", nullable: false),
                    responsable_original_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_alterno_conocido", x => new { x.postulante_id, x.alterno_id });
                });

            migrationBuilder.CreateTable(
                name: "conflicto_conocido",
                schema: "comunicaciones",
                columns: table => new
                {
                    declarante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conflicto_conocido", x => new { x.declarante_id, x.postulante_id });
                });

            migrationBuilder.CreateTable(
                name: "consulta",
                schema: "comunicaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    solicitante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_de_solicitante = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    persona_id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: true),
                    tipo_de_expediente = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    expediente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    asunto = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    derivada_a = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    esperando_desde = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    aviso_sin_respuesta_enviado = table.Column<bool>(type: "boolean", nullable: false),
                    ultimo_mensaje_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    cerrada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_consulta", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "cuenta_de_becario",
                schema: "comunicaciones",
                columns: table => new
                {
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_cuenta_de_becario", x => x.becario_id);
                });

            migrationBuilder.CreateTable(
                name: "expediente_conocido",
                schema: "comunicaciones",
                columns: table => new
                {
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cuenta_id = table.Column<Guid>(type: "uuid", nullable: true),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_expediente_conocido", x => new { x.tipo, x.id });
                });

            migrationBuilder.CreateTable(
                name: "mensaje_de_consulta",
                schema: "comunicaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    autor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rol_del_autor = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    texto = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    adjunto_id = table.Column<Guid>(type: "uuid", nullable: true),
                    nombre_del_adjunto = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    tipo_del_adjunto = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: true),
                    id_cliente = table.Column<Guid>(type: "uuid", nullable: true),
                    enviado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    consulta_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mensaje_de_consulta", x => x.id);
                    table.ForeignKey(
                        name: "fk_mensaje_de_consulta_consulta_consulta_id",
                        column: x => x.consulta_id,
                        principalSchema: "comunicaciones",
                        principalTable: "consulta",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_adjunto_de_consulta_consulta_id",
                schema: "comunicaciones",
                table: "adjunto_de_consulta",
                column: "consulta_id");

            migrationBuilder.CreateIndex(
                name: "ix_alterno_conocido_alterno_id",
                schema: "comunicaciones",
                table: "alterno_conocido",
                column: "alterno_id");

            migrationBuilder.CreateIndex(
                name: "ix_consulta_programa_id_estado",
                schema: "comunicaciones",
                table: "consulta",
                columns: new[] { "programa_id", "estado" });

            migrationBuilder.CreateIndex(
                name: "ix_consulta_solicitante_id",
                schema: "comunicaciones",
                table: "consulta",
                column: "solicitante_id");

            migrationBuilder.CreateIndex(
                name: "ix_expediente_conocido_becario_id",
                schema: "comunicaciones",
                table: "expediente_conocido",
                column: "becario_id");

            migrationBuilder.CreateIndex(
                name: "ix_mensaje_de_consulta_consulta_id_id_cliente",
                schema: "comunicaciones",
                table: "mensaje_de_consulta",
                columns: new[] { "consulta_id", "id_cliente" },
                unique: true,
                filter: "id_cliente IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "adjunto_de_consulta",
                schema: "comunicaciones");

            migrationBuilder.DropTable(
                name: "alterno_conocido",
                schema: "comunicaciones");

            migrationBuilder.DropTable(
                name: "conflicto_conocido",
                schema: "comunicaciones");

            migrationBuilder.DropTable(
                name: "cuenta_de_becario",
                schema: "comunicaciones");

            migrationBuilder.DropTable(
                name: "expediente_conocido",
                schema: "comunicaciones");

            migrationBuilder.DropTable(
                name: "mensaje_de_consulta",
                schema: "comunicaciones");

            migrationBuilder.DropTable(
                name: "consulta",
                schema: "comunicaciones");

            migrationBuilder.DropColumn(
                name: "dias_sin_respuesta",
                schema: "comunicaciones",
                table: "politica_de_comunicacion");
        }
    }
}

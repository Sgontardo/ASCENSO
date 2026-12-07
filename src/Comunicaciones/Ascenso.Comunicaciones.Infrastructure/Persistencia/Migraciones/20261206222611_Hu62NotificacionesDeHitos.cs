using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Comunicaciones.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu62NotificacionesDeHitos : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "notificacion",
                schema: "comunicaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    creada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    leida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    enlace = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    que_ocurrio = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    accion_esperada = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    fecha_limite = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    destinatario_correo = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: true),
                    destinatario_cuenta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    destinatario_nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    destinatario_tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    evento_origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    evento_origen_nombre = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    evento_origen_ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_notificacion", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "entrega",
                schema: "comunicaciones",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    canal = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    intentos = table.Column<int>(type: "integer", nullable: false),
                    ultimo_error = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    enviada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    proximo_intento_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    notificacion_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_entrega", x => x.id);
                    table.ForeignKey(
                        name: "fk_entrega_notificacion_notificacion_id",
                        column: x => x.notificacion_id,
                        principalSchema: "comunicaciones",
                        principalTable: "notificacion",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            // EF Core 8 no indexa columnas de tipos complejos: estos dos índices se crean a mano.
            // I-N2 (RD-26): una notificación por evento de origen, destinatario y tipo.
            migrationBuilder.CreateIndex(
                name: "ix_notificacion_evento_destinatario_tipo",
                schema: "comunicaciones",
                table: "notificacion",
                columns: new[] { "evento_origen_id", "destinatario_cuenta_id", "tipo" },
                unique: true);

            // Centro de notificaciones del usuario.
            migrationBuilder.CreateIndex(
                name: "ix_notificacion_destinatario_creada_en",
                schema: "comunicaciones",
                table: "notificacion",
                columns: new[] { "destinatario_cuenta_id", "creada_en" });

            migrationBuilder.CreateIndex(
                name: "ix_entrega_estado_proximo_intento_en",
                schema: "comunicaciones",
                table: "entrega",
                columns: new[] { "estado", "proximo_intento_en" });

            migrationBuilder.CreateIndex(
                name: "ix_entrega_notificacion_id",
                schema: "comunicaciones",
                table: "entrega",
                column: "notificacion_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "entrega",
                schema: "comunicaciones");

            migrationBuilder.DropTable(
                name: "notificacion",
                schema: "comunicaciones");
        }
    }
}

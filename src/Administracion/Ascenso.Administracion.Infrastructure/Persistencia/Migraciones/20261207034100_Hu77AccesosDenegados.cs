using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Administracion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu77AccesosDenegados : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "acceso_denegado",
                schema: "administracion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operacion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    motivo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    servicio = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: true),
                    recurso_id = table.Column<Guid>(type: "uuid", nullable: true),
                    ocurrido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    disparo_alerta = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_acceso_denegado", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_acceso_denegado_usuario_id_ocurrido_en",
                schema: "administracion",
                table: "acceso_denegado",
                columns: new[] { "usuario_id", "ocurrido_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "acceso_denegado",
                schema: "administracion");
        }
    }
}

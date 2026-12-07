using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Administracion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class CodigosDeVerificacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "codigo_de_verificacion",
                schema: "administracion",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    actor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    operacion = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    huella = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    sal = table.Column<byte[]>(type: "bytea", nullable: false),
                    hash = table.Column<byte[]>(type: "bytea", nullable: false),
                    emitido_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    vence_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    intentos_fallidos = table.Column<int>(type: "integer", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    usado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_codigo_de_verificacion", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_codigo_de_verificacion_actor_id_emitido_en",
                schema: "administracion",
                table: "codigo_de_verificacion",
                columns: new[] { "actor_id", "emitido_en" });

            migrationBuilder.CreateIndex(
                name: "ix_codigo_de_verificacion_actor_id_operacion_huella_emitido_en",
                schema: "administracion",
                table: "codigo_de_verificacion",
                columns: new[] { "actor_id", "operacion", "huella", "emitido_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "codigo_de_verificacion",
                schema: "administracion");
        }
    }
}

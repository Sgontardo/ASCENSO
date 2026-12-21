using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Comunicaciones.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu65AdjuntosEnFirebaseYSms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "adjunto_de_consulta",
                schema: "comunicaciones");

            migrationBuilder.AddColumn<string>(
                name: "destinatario_telefono",
                schema: "comunicaciones",
                table: "notificacion",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "destinatario_telefono",
                schema: "comunicaciones",
                table: "notificacion");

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

            migrationBuilder.CreateIndex(
                name: "ix_adjunto_de_consulta_consulta_id",
                schema: "comunicaciones",
                table: "adjunto_de_consulta",
                column: "consulta_id");
        }
    }
}

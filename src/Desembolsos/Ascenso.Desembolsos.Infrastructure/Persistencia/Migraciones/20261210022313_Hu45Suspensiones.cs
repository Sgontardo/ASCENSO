using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Desembolsos.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu45Suspensiones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "suspension",
                schema: "desembolsos",
                table: "becas_para_pagos",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "version_financiera",
                schema: "desembolsos",
                table: "becas_para_pagos",
                type: "bigint",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "suspensiones_pendientes",
                schema: "desembolsos",
                columns: table => new
                {
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    version_de_estado = table.Column<long>(type: "bigint", nullable: false),
                    contenido = table.Column<string>(type: "text", nullable: false),
                    diagnostico = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_suspensiones_pendientes", x => x.evento_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_suspensiones_pendientes_beca_id_version_de_estado",
                schema: "desembolsos",
                table: "suspensiones_pendientes",
                columns: new[] { "beca_id", "version_de_estado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "suspensiones_pendientes",
                schema: "desembolsos");

            migrationBuilder.DropColumn(
                name: "suspension",
                schema: "desembolsos",
                table: "becas_para_pagos");

            migrationBuilder.DropColumn(
                name: "version_financiera",
                schema: "desembolsos",
                table: "becas_para_pagos");
        }
    }
}

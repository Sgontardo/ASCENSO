using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Reporteria.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu67ConsentimientoDePresentacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "estado",
                schema: "reporteria",
                table: "beca_proyectada",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Otorgada");

            migrationBuilder.AddColumn<DateOnly>(
                name: "finalizada_el",
                schema: "reporteria",
                table: "beca_proyectada",
                type: "date",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "becario_proyectado",
                schema: "reporteria",
                columns: table => new
                {
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    postulante_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_becario_proyectado", x => x.becario_id);
                });

            migrationBuilder.CreateTable(
                name: "consentimiento_de_presentacion",
                schema: "reporteria",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    estado = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    xmin = table.Column<uint>(type: "xid", rowVersion: true, nullable: false),
                    historial = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_consentimiento_de_presentacion", x => x.beca_id);
                });

            migrationBuilder.CreateTable(
                name: "donante_proyectado",
                schema: "reporteria",
                columns: table => new
                {
                    donante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nombre = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    tipo = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_donante_proyectado", x => x.donante_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_beca_proyectada_becario_id",
                schema: "reporteria",
                table: "beca_proyectada",
                column: "becario_id");

            migrationBuilder.CreateIndex(
                name: "ix_becario_proyectado_usuario_id",
                schema: "reporteria",
                table: "becario_proyectado",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ix_consentimiento_de_presentacion_becario_id",
                schema: "reporteria",
                table: "consentimiento_de_presentacion",
                column: "becario_id");

            migrationBuilder.CreateIndex(
                name: "ix_consentimiento_de_presentacion_programa_id_estado",
                schema: "reporteria",
                table: "consentimiento_de_presentacion",
                columns: new[] { "programa_id", "estado" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "becario_proyectado",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "consentimiento_de_presentacion",
                schema: "reporteria");

            migrationBuilder.DropTable(
                name: "donante_proyectado",
                schema: "reporteria");

            migrationBuilder.DropIndex(
                name: "ix_beca_proyectada_becario_id",
                schema: "reporteria",
                table: "beca_proyectada");

            migrationBuilder.DropColumn(
                name: "estado",
                schema: "reporteria",
                table: "beca_proyectada");

            migrationBuilder.DropColumn(
                name: "finalizada_el",
                schema: "reporteria",
                table: "beca_proyectada");
        }
    }
}

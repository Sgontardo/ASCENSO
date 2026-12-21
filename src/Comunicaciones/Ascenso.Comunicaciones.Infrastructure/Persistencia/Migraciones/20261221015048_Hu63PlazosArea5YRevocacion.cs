using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Comunicaciones.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu63PlazosArea5YRevocacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "periodo",
                schema: "comunicaciones",
                table: "plazo",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "beca_vigente_para_plazos",
                schema: "comunicaciones",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    becario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    programa_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vigente = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_beca_vigente_para_plazos", x => x.beca_id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_beca_vigente_para_plazos_vigente_programa_id",
                schema: "comunicaciones",
                table: "beca_vigente_para_plazos",
                columns: new[] { "vigente", "programa_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "beca_vigente_para_plazos",
                schema: "comunicaciones");

            migrationBuilder.DropColumn(
                name: "periodo",
                schema: "comunicaciones",
                table: "plazo");
        }
    }
}

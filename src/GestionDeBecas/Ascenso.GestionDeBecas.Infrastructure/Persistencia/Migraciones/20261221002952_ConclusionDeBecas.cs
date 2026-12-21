using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class ConclusionDeBecas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "cierre_de_renovacion",
                table: "becas",
                type: "text",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "avance_de_conclusion",
                columns: table => new
                {
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_id = table.Column<Guid>(type: "uuid", nullable: false),
                    proceso = table.Column<string>(type: "text", nullable: false),
                    dia = table.Column<DateOnly>(type: "date", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_avance_de_conclusion", x => new { x.beca_id, x.periodo_id, x.proceso, x.dia });
                    table.ForeignKey(
                        name: "fk_avance_de_conclusion_becas_beca_id",
                        column: x => x.beca_id,
                        principalTable: "becas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "avance_de_conclusion");

            migrationBuilder.DropColumn(
                name: "cierre_de_renovacion",
                table: "becas");
        }
    }
}

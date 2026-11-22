using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu19CierreDeRevision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "vencimiento_notificado_en",
                schema: "evaluacion",
                table: "ciclo_de_evaluacion",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "vencimiento_notificado_en",
                schema: "evaluacion",
                table: "ciclo_de_evaluacion");
        }
    }
}

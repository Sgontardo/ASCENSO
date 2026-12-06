using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Comunicaciones.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu64AvisosAlComite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<List<int>>(
                name: "antelaciones_del_comite",
                schema: "comunicaciones",
                table: "politica_de_comunicacion",
                type: "integer[]",
                nullable: false,
                defaultValueSql: "'{72,24}'"); // las políticas que ya existían toman las horas por defecto

            migrationBuilder.AddColumn<int>(
                name: "asignaciones_sin_avisar",
                schema: "comunicaciones",
                table: "plazo",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "avisos_enviados",
                schema: "comunicaciones",
                table: "plazo",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<List<Guid>>(
                name: "evaluaciones",
                schema: "comunicaciones",
                table: "plazo",
                type: "uuid[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "ultima_asignacion_en",
                schema: "comunicaciones",
                table: "plazo",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_plazo_asignaciones_sin_avisar",
                schema: "comunicaciones",
                table: "plazo",
                column: "asignaciones_sin_avisar",
                filter: "asignaciones_sin_avisar > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_plazo_asignaciones_sin_avisar",
                schema: "comunicaciones",
                table: "plazo");

            migrationBuilder.DropColumn(
                name: "antelaciones_del_comite",
                schema: "comunicaciones",
                table: "politica_de_comunicacion");

            migrationBuilder.DropColumn(
                name: "asignaciones_sin_avisar",
                schema: "comunicaciones",
                table: "plazo");

            migrationBuilder.DropColumn(
                name: "avisos_enviados",
                schema: "comunicaciones",
                table: "plazo");

            migrationBuilder.DropColumn(
                name: "evaluaciones",
                schema: "comunicaciones",
                table: "plazo");

            migrationBuilder.DropColumn(
                name: "ultima_asignacion_en",
                schema: "comunicaciones",
                table: "plazo");
        }
    }
}

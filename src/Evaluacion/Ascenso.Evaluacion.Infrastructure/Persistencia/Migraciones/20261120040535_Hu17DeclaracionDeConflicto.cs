using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu17DeclaracionDeConflicto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "causa_conflicto",
                schema: "evaluacion",
                table: "evaluacion",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "declarada_en",
                schema: "evaluacion",
                table: "evaluacion",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "explicacion_conflicto",
                schema: "evaluacion",
                table: "evaluacion",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "tiene_conflicto",
                schema: "evaluacion",
                table: "evaluacion",
                type: "boolean",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "causa_conflicto",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "declarada_en",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "explicacion_conflicto",
                schema: "evaluacion",
                table: "evaluacion");

            migrationBuilder.DropColumn(
                name: "tiene_conflicto",
                schema: "evaluacion",
                table: "evaluacion");
        }
    }
}

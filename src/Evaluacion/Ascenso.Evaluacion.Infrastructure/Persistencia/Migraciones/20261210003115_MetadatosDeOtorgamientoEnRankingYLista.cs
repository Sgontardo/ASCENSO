using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Evaluacion.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class MetadatosDeOtorgamientoEnRankingYLista : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "periodo_academico_id",
                schema: "evaluacion",
                table: "ranking",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "carrera_id",
                schema: "evaluacion",
                table: "posicion_en_ranking",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "identificacion",
                schema: "evaluacion",
                table: "posicion_en_ranking",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "universidad_id",
                schema: "evaluacion",
                table: "posicion_en_ranking",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "periodo_academico_id",
                schema: "evaluacion",
                table: "lista_de_espera",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "carrera_id",
                schema: "evaluacion",
                table: "entrada_de_lista_de_espera",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "identificacion",
                schema: "evaluacion",
                table: "entrada_de_lista_de_espera",
                type: "character varying(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<Guid>(
                name: "universidad_id",
                schema: "evaluacion",
                table: "entrada_de_lista_de_espera",
                type: "uuid",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "periodo_academico_id",
                schema: "evaluacion",
                table: "ranking");

            migrationBuilder.DropColumn(
                name: "carrera_id",
                schema: "evaluacion",
                table: "posicion_en_ranking");

            migrationBuilder.DropColumn(
                name: "identificacion",
                schema: "evaluacion",
                table: "posicion_en_ranking");

            migrationBuilder.DropColumn(
                name: "universidad_id",
                schema: "evaluacion",
                table: "posicion_en_ranking");

            migrationBuilder.DropColumn(
                name: "periodo_academico_id",
                schema: "evaluacion",
                table: "lista_de_espera");

            migrationBuilder.DropColumn(
                name: "carrera_id",
                schema: "evaluacion",
                table: "entrada_de_lista_de_espera");

            migrationBuilder.DropColumn(
                name: "identificacion",
                schema: "evaluacion",
                table: "entrada_de_lista_de_espera");

            migrationBuilder.DropColumn(
                name: "universidad_id",
                schema: "evaluacion",
                table: "entrada_de_lista_de_espera");
        }
    }
}

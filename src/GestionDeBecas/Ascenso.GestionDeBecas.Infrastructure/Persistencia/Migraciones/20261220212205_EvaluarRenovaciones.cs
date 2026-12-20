using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class EvaluarRenovaciones : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "decision",
                table: "renovaciones",
                type: "jsonb",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "disponible_consultado_en",
                table: "renovaciones",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "intentos_de_liberacion",
                table: "renovaciones",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "liberada_en",
                table: "renovaciones",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "monto_liberado",
                table: "renovaciones",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "operacion_de_liberacion_id",
                table: "renovaciones",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "proxima_liberacion_en",
                table: "renovaciones",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "ultimo_disponible_informado",
                table: "renovaciones",
                type: "numeric",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ultimo_error_de_liberacion",
                table: "renovaciones",
                type: "text",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_renovaciones_operacion_de_liberacion_id",
                table: "renovaciones",
                column: "operacion_de_liberacion_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_renovaciones_proxima_liberacion_en",
                table: "renovaciones",
                column: "proxima_liberacion_en");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_renovaciones_operacion_de_liberacion_id",
                table: "renovaciones");

            migrationBuilder.DropIndex(
                name: "ix_renovaciones_proxima_liberacion_en",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "decision",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "disponible_consultado_en",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "intentos_de_liberacion",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "liberada_en",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "monto_liberado",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "operacion_de_liberacion_id",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "proxima_liberacion_en",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "ultimo_disponible_informado",
                table: "renovaciones");

            migrationBuilder.DropColumn(
                name: "ultimo_error_de_liberacion",
                table: "renovaciones");
        }
    }
}

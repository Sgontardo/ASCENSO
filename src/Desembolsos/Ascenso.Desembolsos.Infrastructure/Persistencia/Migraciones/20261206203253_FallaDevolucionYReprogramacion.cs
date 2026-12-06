using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Desembolsos.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class FallaDevolucionYReprogramacion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "cancelado_en",
                schema: "desembolsos",
                table: "desembolsos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "causa_de_cancelacion",
                schema: "desembolsos",
                table: "desembolsos",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "devolucion_fecha",
                schema: "desembolsos",
                table: "desembolsos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "devolucion_moneda",
                schema: "desembolsos",
                table: "desembolsos",
                type: "character varying(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "devolucion_monto",
                schema: "desembolsos",
                table: "desembolsos",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "devolucion_motivo",
                schema: "desembolsos",
                table: "desembolsos",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "devolucion_referencia",
                schema: "desembolsos",
                table: "desembolsos",
                type: "character varying(120)",
                maxLength: 120,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "devuelto_en",
                schema: "desembolsos",
                table: "desembolsos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "falla_fecha",
                schema: "desembolsos",
                table: "desembolsos",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "falla_motivo",
                schema: "desembolsos",
                table: "desembolsos",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "fallido_en",
                schema: "desembolsos",
                table: "desembolsos",
                type: "timestamp with time zone",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "cancelado_en",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "causa_de_cancelacion",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "devolucion_fecha",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "devolucion_moneda",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "devolucion_monto",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "devolucion_motivo",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "devolucion_referencia",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "devuelto_en",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "falla_fecha",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "falla_motivo",
                schema: "desembolsos",
                table: "desembolsos");

            migrationBuilder.DropColumn(
                name: "fallido_en",
                schema: "desembolsos",
                table: "desembolsos");
        }
    }
}

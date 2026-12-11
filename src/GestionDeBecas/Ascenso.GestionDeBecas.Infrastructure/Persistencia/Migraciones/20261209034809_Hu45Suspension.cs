using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu45Suspension : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "accion_esperada",
                table: "becas",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "actor_suspension",
                table: "becas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "fecha_de_revision",
                table: "becas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_suspension",
                table: "becas",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "suspendida_en",
                table: "becas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "suspension_id",
                table: "becas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "tipo_suspension",
                table: "becas",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<long>(
                name: "version_financiera",
                table: "becas",
                type: "bigint",
                nullable: true);
            migrationBuilder.Sql("""
                UPDATE becas SET version_financiera = version_de_estado
                WHERE (estado = 'Otorgada' AND version_de_estado = 1)
                   OR (estado = 'Activa' AND version_de_estado = 2)
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "accion_esperada",
                table: "becas");

            migrationBuilder.DropColumn(
                name: "actor_suspension",
                table: "becas");

            migrationBuilder.DropColumn(
                name: "fecha_de_revision",
                table: "becas");

            migrationBuilder.DropColumn(
                name: "motivo_suspension",
                table: "becas");

            migrationBuilder.DropColumn(
                name: "suspendida_en",
                table: "becas");

            migrationBuilder.DropColumn(
                name: "suspension_id",
                table: "becas");

            migrationBuilder.DropColumn(
                name: "tipo_suspension",
                table: "becas");

            migrationBuilder.DropColumn(
                name: "version_financiera",
                table: "becas");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class EvaluacionDePausas : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "aplicada_en",
                table: "solicitudes_de_pausa",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "causa_no_aplicacion",
                table: "solicitudes_de_pausa",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "decidida_en",
                table: "solicitudes_de_pausa",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "decidida_por",
                table: "solicitudes_de_pausa",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_rechazo",
                table: "solicitudes_de_pausa",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "no_aplicable_en",
                table: "solicitudes_de_pausa",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "reactivada_en",
                table: "solicitudes_de_pausa",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "suspension_id",
                table: "solicitudes_de_pausa",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_de_pausa_inicio_id",
                table: "solicitudes_de_pausa",
                columns: new[] { "inicio", "id" },
                filter: "estado = 'Aprobada' AND aplicada_en IS NULL AND no_aplicable_en IS NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pausa_aplicacion",
                table: "solicitudes_de_pausa",
                sql: "(aplicada_en IS NULL OR no_aplicable_en IS NULL) AND (aplicada_en IS NULL) = (suspension_id IS NULL) AND (no_aplicable_en IS NULL) = (causa_no_aplicacion IS NULL)");

        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_solicitudes_de_pausa_inicio_id",
                table: "solicitudes_de_pausa");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pausa_aplicacion",
                table: "solicitudes_de_pausa");

            migrationBuilder.DropColumn(
                name: "aplicada_en",
                table: "solicitudes_de_pausa");

            migrationBuilder.DropColumn(
                name: "causa_no_aplicacion",
                table: "solicitudes_de_pausa");

            migrationBuilder.DropColumn(
                name: "decidida_en",
                table: "solicitudes_de_pausa");

            migrationBuilder.DropColumn(
                name: "decidida_por",
                table: "solicitudes_de_pausa");

            migrationBuilder.DropColumn(
                name: "motivo_rechazo",
                table: "solicitudes_de_pausa");

            migrationBuilder.DropColumn(
                name: "no_aplicable_en",
                table: "solicitudes_de_pausa");

            migrationBuilder.DropColumn(
                name: "reactivada_en",
                table: "solicitudes_de_pausa");

            migrationBuilder.DropColumn(
                name: "suspension_id",
                table: "solicitudes_de_pausa");

        }
    }
}

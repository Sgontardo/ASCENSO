using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class SolicitudesDePausa : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "solicitudes_de_pausa",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    motivo = table.Column<string>(type: "text", nullable: false),
                    inicio = table.Column<DateOnly>(type: "date", nullable: false),
                    fin = table.Column<DateOnly>(type: "date", nullable: false),
                    justificante = table.Column<string>(type: "text", nullable: false),
                    duracion_maxima_aplicada_en_dias = table.Column<int>(type: "integer", nullable: false),
                    coordinador_id = table.Column<Guid>(type: "uuid", nullable: false),
                    urgente = table.Column<bool>(type: "boolean", nullable: false),
                    solicitada_por = table.Column<Guid>(type: "uuid", nullable: false),
                    solicitada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    estado = table.Column<string>(type: "text", nullable: false),
                    retirada_por = table.Column<Guid>(type: "uuid", nullable: true),
                    retirada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_solicitudes_de_pausa", x => x.id);
                    table.CheckConstraint("ck_pausa_estado", "estado IN ('Pendiente','Aprobada','Rechazada','Retirada')");
                    table.CheckConstraint("ck_pausa_fechas", "fin > inicio AND duracion_maxima_aplicada_en_dias >= fin - inicio + 1");
                    table.CheckConstraint("ck_pausa_retiro", "(estado = 'Retirada') = (retirada_en IS NOT NULL) AND (retirada_en IS NULL) = (retirada_por IS NULL)");
                    table.ForeignKey(
                        name: "fk_solicitudes_de_pausa_becas_beca_id",
                        column: x => x.beca_id,
                        principalTable: "becas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_de_pausa_beca_id",
                table: "solicitudes_de_pausa",
                column: "beca_id",
                unique: true,
                filter: "estado = 'Pendiente'");

            migrationBuilder.CreateIndex(
                name: "ix_solicitudes_de_pausa_beca_id_solicitada_en",
                table: "solicitudes_de_pausa",
                columns: new[] { "beca_id", "solicitada_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "solicitudes_de_pausa");
        }
    }
}

using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu54EvaluacionDePermanencia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "evaluaciones_permanencia",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    seguimiento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    reporte_id = table.Column<Guid>(type: "uuid", nullable: false),
                    resultado = table.Column<string>(type: "text", nullable: false),
                    resultados_condiciones = table.Column<string>(type: "jsonb", nullable: false),
                    consecuencia = table.Column<int>(type: "integer", nullable: true),
                    evaluada_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    discrepancia = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_evaluaciones_permanencia", x => x.id);
                    table.ForeignKey(
                        name: "fk_evaluaciones_permanencia_reporte_fila_reporte_id",
                        column: x => x.reporte_id,
                        principalTable: "reportes_academicos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_evaluaciones_permanencia_seguimiento_fila_seguimiento_id",
                        column: x => x.seguimiento_id,
                        principalTable: "seguimientos_academicos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_evaluaciones_permanencia_reporte_id",
                table: "evaluaciones_permanencia",
                column: "reporte_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_evaluaciones_permanencia_seguimiento_id_evaluada_en",
                table: "evaluaciones_permanencia",
                columns: new[] { "seguimiento_id", "evaluada_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "evaluaciones_permanencia");
        }
    }
}

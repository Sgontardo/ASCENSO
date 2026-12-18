using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu53AlertaReporteNoEntregado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "avisos_de_reporte",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    seguimiento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    beca_id = table.Column<Guid>(type: "uuid", nullable: false),
                    periodo_academico_id = table.Column<Guid>(type: "uuid", nullable: false),
                    dia = table.Column<DateOnly>(type: "date", nullable: false),
                    numero_de_aviso = table.Column<int>(type: "integer", nullable: false),
                    dias_de_atraso = table.Column<int>(type: "integer", nullable: false),
                    instante = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    evento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    coordinador_id = table.Column<Guid>(type: "uuid", nullable: true),
                    evento_resumen_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_avisos_de_reporte", x => x.id);
                    table.CheckConstraint("ck_aviso_positivo", "numero_de_aviso > 0 AND dias_de_atraso > 0");
                    table.ForeignKey(
                        name: "fk_avisos_de_reporte_seguimiento_fila_seguimiento_id",
                        column: x => x.seguimiento_id,
                        principalTable: "seguimientos_academicos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "consecuencias_propuestas",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    seguimiento_id = table.Column<Guid>(type: "uuid", nullable: false),
                    origen = table.Column<string>(type: "text", nullable: false),
                    origen_id = table.Column<Guid>(type: "uuid", nullable: false),
                    consecuencia = table.Column<int>(type: "integer", nullable: false),
                    estado = table.Column<string>(type: "text", nullable: false),
                    propuesta_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    consecuencia_elegida = table.Column<int>(type: "integer", nullable: true),
                    justificacion = table.Column<string>(type: "text", nullable: true),
                    decidida_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    decidida_por = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_consecuencias_propuestas", x => x.id);
                    table.ForeignKey(
                        name: "fk_consecuencias_propuestas_seguimiento_fila_seguimiento_id",
                        column: x => x.seguimiento_id,
                        principalTable: "seguimientos_academicos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_avisos_de_reporte_beca_id_periodo_academico_id_dia",
                table: "avisos_de_reporte",
                columns: new[] { "beca_id", "periodo_academico_id", "dia" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_avisos_de_reporte_beca_id_periodo_academico_id_numero_de_av",
                table: "avisos_de_reporte",
                columns: new[] { "beca_id", "periodo_academico_id", "numero_de_aviso" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_avisos_de_reporte_evento_id",
                table: "avisos_de_reporte",
                column: "evento_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_avisos_de_reporte_evento_resumen_id",
                table: "avisos_de_reporte",
                column: "evento_resumen_id");

            migrationBuilder.CreateIndex(
                name: "ix_avisos_de_reporte_seguimiento_id",
                table: "avisos_de_reporte",
                column: "seguimiento_id");

            migrationBuilder.CreateIndex(
                name: "ix_consecuencias_propuestas_origen_origen_id",
                table: "consecuencias_propuestas",
                columns: new[] { "origen", "origen_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_consecuencias_propuestas_seguimiento_id",
                table: "consecuencias_propuestas",
                column: "seguimiento_id",
                unique: true,
                filter: "origen = 'ReporteNoEntregado'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "avisos_de_reporte");

            migrationBuilder.DropTable(
                name: "consecuencias_propuestas");
        }
    }
}

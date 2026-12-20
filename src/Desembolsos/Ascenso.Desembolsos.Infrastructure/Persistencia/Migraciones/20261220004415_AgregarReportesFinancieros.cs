using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Desembolsos.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class AgregarReportesFinancieros : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "reportes_financieros",
                schema: "desembolsos",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    solicitante_id = table.Column<Guid>(type: "uuid", nullable: false),
                    rol = table.Column<string>(type: "text", nullable: false),
                    criterios = table.Column<string>(type: "jsonb", nullable: false),
                    segundo_plano = table.Column<bool>(type: "boolean", nullable: false),
                    estado = table.Column<string>(type: "text", nullable: false),
                    ruta_archivo = table.Column<string>(type: "text", nullable: true),
                    resultado = table.Column<string>(type: "jsonb", nullable: true),
                    solicitado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    iniciado_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    fecha_de_corte = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    expira_en = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_reportes_financieros", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_reportes_financieros_estado_solicitado_en",
                schema: "desembolsos",
                table: "reportes_financieros",
                columns: new[] { "estado", "solicitado_en" });

            migrationBuilder.CreateIndex(
                name: "ix_reportes_financieros_expira_en",
                schema: "desembolsos",
                table: "reportes_financieros",
                column: "expira_en");

            migrationBuilder.CreateIndex(
                name: "ix_reportes_financieros_solicitante_id_solicitado_en",
                schema: "desembolsos",
                table: "reportes_financieros",
                columns: new[] { "solicitante_id", "solicitado_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "reportes_financieros",
                schema: "desembolsos");
        }
    }
}

using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Desembolsos.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class DistinguirRemanenteParcialEIndiceOutbox : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "es_remanente_parcial",
                schema: "desembolsos",
                table: "desembolsos",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ix_outbox_tipo_evento_procesado_en",
                schema: "desembolsos",
                table: "outbox",
                columns: new[] { "tipo_evento", "procesado_en" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_outbox_tipo_evento_procesado_en",
                schema: "desembolsos",
                table: "outbox");

            migrationBuilder.DropColumn(
                name: "es_remanente_parcial",
                schema: "desembolsos",
                table: "desembolsos");
        }
    }
}

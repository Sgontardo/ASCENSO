using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class IndiceLineaDeTiempo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateIndex(
                name: "ix_bitacora_agregado_id_ocurrido_en_evento_id",
                table: "bitacora",
                columns: new[] { "agregado_id", "ocurrido_en", "evento_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ix_bitacora_agregado_id_ocurrido_en_evento_id",
                table: "bitacora");
        }
    }
}

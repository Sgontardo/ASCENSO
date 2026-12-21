using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Ascenso.Comunicaciones.Infrastructure.Persistencia.Migraciones
{
    /// <inheritdoc />
    public partial class Hu64LotesDeAvisoAlComite : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "lotes_sin_avisar",
                schema: "comunicaciones",
                table: "plazo",
                type: "jsonb",
                nullable: false,
                defaultValueSql: "'[]'::jsonb");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "lotes_sin_avisar",
                schema: "comunicaciones",
                table: "plazo");
        }
    }
}

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(PostulacionesDbContext))]
[Migration("20261201030000_AnulacionNoElegible")]
public sealed class AnulacionNoElegible : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.CreateTable("rankings_emitidos", table => new
        {
            ciclo_id = table.Column<Guid>(nullable: false),
            reserva_desde = table.Column<DateTimeOffset>(nullable: true),
            emitido_en = table.Column<DateTimeOffset>(nullable: true)
        }, schema: "postulaciones", constraints: table => table.PrimaryKey("pk_rankings_emitidos", r => r.ciclo_id));

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.DropTable("rankings_emitidos", "postulaciones");
}

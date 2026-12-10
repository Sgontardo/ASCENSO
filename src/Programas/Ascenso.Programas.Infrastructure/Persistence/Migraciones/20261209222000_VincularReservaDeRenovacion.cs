using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones;

[DbContext(typeof(BecasDbContext))]
[Migration("20261209222000_VincularReservaDeRenovacion")]
public sealed class VincularReservaDeRenovacion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.AddColumn<Guid>("beca_de_renovacion_id", "reservas_de_presupuesto",
            type: "uuid", schema: "programas", nullable: true);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropColumn("beca_de_renovacion_id", "reservas_de_presupuesto", "programas");
}

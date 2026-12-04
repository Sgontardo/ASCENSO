using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones;

[DbContext(typeof(BecasDbContext))]
[Migration("20261129120000_RepararVistaDePresupuesto")]
public sealed class RepararVistaDePresupuesto : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql(CargaInicialDeLaVistaDePresupuesto.ActualizarSql);

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        // La vista contiene datos derivados del estado actual y no requiere revertir filas.
    }
}

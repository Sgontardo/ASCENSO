using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261212223000_DatosDeAceptacion")]
public sealed class DatosDeAceptacion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE respuestas_de_ofertas_ensayo ADD COLUMN datos_aceptacion text;");

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("ALTER TABLE respuestas_de_ofertas_ensayo DROP COLUMN datos_aceptacion;");
}

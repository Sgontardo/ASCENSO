using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261209230000_PublicacionDeEmision")]
public sealed class PublicacionDeEmision : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE intentos_de_emision ADD COLUMN datos_publicacion text;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE intentos_de_emision DROP COLUMN datos_publicacion;
        """);
}

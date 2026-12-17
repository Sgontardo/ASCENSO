using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261212222000_OfertasVigentesPorPostulacion")]
public sealed class OfertasVigentesPorPostulacion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE UNIQUE INDEX ux_ofertas_gestion_postulacion_vigente
            ON ofertas_de_beca (postulacion_id) WHERE estado IN ('Emitida', 'Aceptada');
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP INDEX ux_ofertas_gestion_postulacion_vigente;");
}

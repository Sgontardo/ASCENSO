using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261212215000_RechazoDeOferta")]
public sealed class RechazoDeOferta : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE respuestas_de_ofertas_ensayo DROP CONSTRAINT respuestas_de_ofertas_ensayo_estado_objetivo_check;
        ALTER TABLE respuestas_de_ofertas_ensayo ADD CONSTRAINT respuestas_de_ofertas_ensayo_estado_objetivo_check
            CHECK (estado_objetivo IN ('Aceptada', 'Expirada', 'Rechazada'));
        ALTER TABLE respuestas_de_ofertas_ensayo ADD COLUMN motivo_de_rechazo text;
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE respuestas_de_ofertas_ensayo DROP CONSTRAINT respuestas_de_ofertas_ensayo_estado_objetivo_check;
        ALTER TABLE respuestas_de_ofertas_ensayo ADD CONSTRAINT respuestas_de_ofertas_ensayo_estado_objetivo_check
            CHECK (estado_objetivo IN ('Aceptada', 'Expirada'));
        ALTER TABLE respuestas_de_ofertas_ensayo DROP COLUMN motivo_de_rechazo;
        """);
}

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261212212000_RespuestasDeOfertasDeEnsayo")]
public sealed class RespuestasDeOfertasDeEnsayo : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE respuestas_de_ofertas_ensayo (
            oferta_id uuid PRIMARY KEY REFERENCES ofertas_de_beca(id),
            operacion_id uuid NOT NULL UNIQUE,
            estado_objetivo text NOT NULL CHECK (estado_objetivo IN ('Aceptada', 'Expirada')),
            beca_id uuid,
            becario_id uuid,
            actor_id uuid NOT NULL,
            decidida_en timestamptz NOT NULL,
            monto_liberado numeric,
            CHECK ((estado_objetivo = 'Aceptada') = (beca_id IS NOT NULL AND becario_id IS NOT NULL))
        );
        CREATE TABLE reemplazos_de_ofertas_ensayo (
            oferta_expirada_id uuid PRIMARY KEY REFERENCES ofertas_de_beca(id),
            oferta_id uuid NOT NULL UNIQUE REFERENCES ofertas_de_beca(id) ON DELETE CASCADE
        );
        """);

    protected override void Down(MigrationBuilder migrationBuilder) =>
        migrationBuilder.Sql("DROP TABLE reemplazos_de_ofertas_ensayo; DROP TABLE respuestas_de_ofertas_ensayo;");
}

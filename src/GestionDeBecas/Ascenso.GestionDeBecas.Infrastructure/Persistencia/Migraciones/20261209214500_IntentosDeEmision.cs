using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261209214500_IntentosDeEmision")]
public sealed class IntentosDeEmision : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        CREATE TABLE intentos_de_emision (
            oferta_id uuid PRIMARY KEY,
            programa_id uuid NOT NULL,
            postulacion_id uuid NOT NULL,
            periodo_academico_id uuid NOT NULL,
            monto numeric(18,2) NOT NULL CHECK (monto > 0),
            carta_referencia text NOT NULL,
            operacion_reserva_id uuid NOT NULL UNIQUE,
            operacion_liberacion_id uuid NOT NULL UNIQUE,
            reserva_id uuid,
            estado text NOT NULL CHECK (estado IN ('Pendiente', 'Emitida', 'SinReserva', 'PorCompensar', 'Compensada')),
            CHECK (estado NOT IN ('Emitida', 'PorCompensar', 'Compensada') OR reserva_id IS NOT NULL)
        );
        CREATE UNIQUE INDEX ux_intentos_emision_postulacion
            ON intentos_de_emision (programa_id, postulacion_id) WHERE estado = 'Emitida';
        """);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("DROP TABLE intentos_de_emision;");
}

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261209214600_ReversionDeIntentosDeEmision")]
public sealed class ReversionDeIntentosDeEmision : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE intentos_de_emision
            DROP CONSTRAINT intentos_de_emision_estado_check,
            DROP CONSTRAINT intentos_de_emision_check,
            ADD CONSTRAINT intentos_de_emision_estado_check
                CHECK (estado IN ('Pendiente', 'Emitida', 'SinReserva', 'PorCompensar', 'Revirtiendo', 'Compensada')),
            ADD CONSTRAINT intentos_de_emision_check
                CHECK (estado NOT IN ('Emitida', 'PorCompensar', 'Revirtiendo', 'Compensada') OR reserva_id IS NOT NULL);
        DROP INDEX ux_intentos_emision_postulacion;
        CREATE UNIQUE INDEX ux_intentos_emision_postulacion
            ON intentos_de_emision (programa_id, postulacion_id) WHERE estado IN ('Emitida', 'Revirtiendo');
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE intentos_de_emision
            DROP CONSTRAINT intentos_de_emision_estado_check,
            DROP CONSTRAINT intentos_de_emision_check,
            ADD CONSTRAINT intentos_de_emision_estado_check
                CHECK (estado IN ('Pendiente', 'Emitida', 'SinReserva', 'PorCompensar', 'Compensada')),
            ADD CONSTRAINT intentos_de_emision_check
                CHECK (estado NOT IN ('Emitida', 'PorCompensar', 'Compensada') OR reserva_id IS NOT NULL);
        DROP INDEX ux_intentos_emision_postulacion;
        CREATE UNIQUE INDEX ux_intentos_emision_postulacion
            ON intentos_de_emision (programa_id, postulacion_id) WHERE estado = 'Emitida';
        """);
}

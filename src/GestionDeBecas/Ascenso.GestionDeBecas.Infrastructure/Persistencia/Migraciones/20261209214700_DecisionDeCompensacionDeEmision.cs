using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia.Migraciones;

[DbContext(typeof(GestionDeBecasDbContext))]
[Migration("20261209214700_DecisionDeCompensacionDeEmision")]
public sealed class DecisionDeCompensacionDeEmision : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE intentos_de_emision
            DROP CONSTRAINT intentos_de_emision_estado_check,
            DROP CONSTRAINT intentos_de_emision_check,
            ADD CONSTRAINT intentos_de_emision_estado_check
                CHECK (estado IN ('Pendiente', 'Emitida', 'SinReserva', 'PorCompensar', 'Compensando', 'Revirtiendo', 'Compensada')),
            ADD CONSTRAINT intentos_de_emision_check
                CHECK (estado NOT IN ('Emitida', 'PorCompensar', 'Compensando', 'Revirtiendo', 'Compensada') OR reserva_id IS NOT NULL);
        """);

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.Sql("""
        ALTER TABLE intentos_de_emision
            DROP CONSTRAINT intentos_de_emision_estado_check,
            DROP CONSTRAINT intentos_de_emision_check,
            ADD CONSTRAINT intentos_de_emision_estado_check
                CHECK (estado IN ('Pendiente', 'Emitida', 'SinReserva', 'PorCompensar', 'Revirtiendo', 'Compensada')),
            ADD CONSTRAINT intentos_de_emision_check
                CHECK (estado NOT IN ('Emitida', 'PorCompensar', 'Revirtiendo', 'Compensada') OR reserva_id IS NOT NULL);
        """);
}

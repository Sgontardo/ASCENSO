using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones;

[DbContext(typeof(BecasDbContext))]
[Migration("20261209201000_ConservarMontoConfirmadoDeLiberacion")]
public sealed class ConservarMontoConfirmadoDeLiberacion : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<decimal>(
            name: "monto_liberado_original", schema: "programas", table: "reservas_de_presupuesto",
            type: "numeric(18,2)", precision: 18, scale: 2, nullable: true);

        migrationBuilder.Sql("""
            UPDATE programas.reservas_de_presupuesto AS reserva
            SET monto_liberado_original = historial.monto
            FROM (
                SELECT contenido->>'reservaId' AS reserva_id, MIN((contenido->>'monto')::numeric) AS monto
                FROM programas.outbox
                WHERE tipo = 'PresupuestoLiberado' AND jsonb_typeof(contenido->'monto') = 'number'
                GROUP BY contenido->>'reservaId'
                HAVING COUNT(DISTINCT contenido->>'monto') = 1
            ) AS historial
            WHERE reserva.estado = 'Liberada' AND reserva.id::text = historial.reserva_id;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropColumn(
            name: "monto_liberado_original", schema: "programas", table: "reservas_de_presupuesto");
}

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones;

[DbContext(typeof(BecasDbContext))]
[Migration("20261209195500_ConservarOfertaOriginalDeReserva")]
public sealed class ConservarOfertaOriginalDeReserva : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<Guid>(
            name: "oferta_original_id", schema: "programas", table: "reservas_de_presupuesto", type: "uuid", nullable: true);

        migrationBuilder.Sql("""
            UPDATE programas.reservas_de_presupuesto
            SET oferta_original_id = origen_id
            WHERE origen = 'Oferta';

            UPDATE programas.reservas_de_presupuesto AS reserva
            SET oferta_original_id = oferta.id
            FROM programas.ofertas_de_beca AS oferta
            WHERE reserva.origen = 'Beca' AND reserva.id = oferta.reserva_id AND reserva.origen_id = oferta.beca_id;
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.DropColumn(
            name: "oferta_original_id", schema: "programas", table: "reservas_de_presupuesto");
}

using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Programas.Infrastructure.Persistence.Migraciones;

[DbContext(typeof(BecasDbContext))]
[Migration("20261130120000_VincularReservasDeOfertasAceptadas")]
public sealed class VincularReservasDeOfertasAceptadas : Migration
{
    public const string VincularSql = """
        UPDATE programas.reservas_de_presupuesto AS reserva
        SET origen = 'Beca', origen_id = oferta.beca_id
        FROM programas.ofertas_de_beca AS oferta
        WHERE reserva.id = oferta.reserva_id
          AND reserva.programa_id = oferta.programa_id
          AND reserva.origen = 'Oferta' AND reserva.origen_id = oferta.id
          AND oferta.estado = 'Aceptada'
          AND oferta.beca_id <> '00000000-0000-0000-0000-000000000000'::uuid;
        """ + "\n" + ActualizarDesgloseSql;

    private const string ActualizarDesgloseSql = """
        UPDATE programas.vista_presupuesto_de_programas AS vista
        SET ofertas_emitidas = cifras.ofertas, becas_sin_desembolsar = cifras.becas, calculado_en = now()
        FROM (
            SELECT programa_id,
                   COALESCE(SUM(monto_reservado - monto_desembolsado) FILTER (WHERE origen = 'Oferta'), 0) AS ofertas,
                   COALESCE(SUM(monto_reservado - monto_desembolsado) FILTER (WHERE origen = 'Beca'), 0) AS becas
            FROM programas.reservas_de_presupuesto
            WHERE estado = 'Vigente'
            GROUP BY programa_id
        ) AS cifras
        WHERE vista.programa_id = cifras.programa_id
          AND (vista.ofertas_emitidas, vista.becas_sin_desembolsar) IS DISTINCT FROM (cifras.ofertas, cifras.becas);
        """;

    protected override void Up(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql(VincularSql);

    protected override void Down(MigrationBuilder migrationBuilder)
        => migrationBuilder.Sql("""
            UPDATE programas.reservas_de_presupuesto AS reserva
            SET origen = 'Oferta', origen_id = oferta.id
            FROM programas.ofertas_de_beca AS oferta
            WHERE reserva.id = oferta.reserva_id
              AND reserva.programa_id = oferta.programa_id
              AND reserva.origen = 'Beca' AND reserva.origen_id = oferta.beca_id
              AND oferta.estado = 'Aceptada';
            """ + "\n" + ActualizarDesgloseSql);
}

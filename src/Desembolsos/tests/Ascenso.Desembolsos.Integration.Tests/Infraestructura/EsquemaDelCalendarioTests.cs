using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public class EsquemaDelCalendarioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly PostgresFixture _pg;

    public EsquemaDelCalendarioTests(PostgresFixture pg) => _pg = pg;

    private static CalendarioFila Calendario(Guid becaId, string periodo, int anio, int numero) => new()
    {
        CalendarioId = Guid.NewGuid(), BecaId = becaId, BecarioId = Guid.NewGuid(),
        Periodo = periodo, PeriodoAnio = anio, PeriodoNumero = numero, Modalidad = "Mensual",
        MontoAprobado = 1200m, Moneda = "USD", CreadoEn = Ahora, ActualizadoEn = Ahora
    };

    [Fact]
    public async Task Dos_calendarios_del_mismo_periodo_en_formatos_distintos_violan_la_unicidad()
    {
        var beca = Guid.NewGuid();
        await using (var db = _pg.CrearContexto())
        {
            db.Calendarios.Add(Calendario(beca, "2026-1", 2026, 1));
            await db.SaveChangesAsync(Ct);
        }

        await using var db2 = _pg.CrearContexto();
        db2.Calendarios.Add(Calendario(beca, "2026-I", 2026, 1));

        var guardar = () => db2.SaveChangesAsync(Ct);

        var ex = await guardar.Should().ThrowAsync<DbUpdateException>();
        ex.Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be("ux_calendarios_beca_periodo");
    }

    [Fact]
    public async Task El_mismo_periodo_en_otra_beca_o_otro_periodo_en_la_misma_beca_es_valido()
    {
        var beca = Guid.NewGuid();
        await using var db = _pg.CrearContexto();
        db.Calendarios.AddRange(
            Calendario(beca, "2026-1", 2026, 1),
            Calendario(beca, "2026-2", 2026, 2),
            Calendario(Guid.NewGuid(), "2026-1", 2026, 1));

        var guardar = () => db.SaveChangesAsync(Ct);

        await guardar.Should().NotThrowAsync();
    }

    [Fact]
    public async Task No_se_puede_borrar_un_calendario_con_desembolsos()
    {
        var calendario = Calendario(Guid.NewGuid(), "2026-1", 2026, 1);
        await using (var db = _pg.CrearContexto())
        {
            db.Calendarios.Add(calendario);
            db.Desembolsos.Add(new DesembolsoFila
            {
                DesembolsoId = Guid.NewGuid(), CalendarioId = calendario.CalendarioId, Monto = 300m,
                FechaProgramada = new DateOnly(2026, 3, 1), DestinatarioTipo = "Becario",
                DestinatarioId = Guid.NewGuid(), Estado = "Programado"
            });
            await db.SaveChangesAsync(Ct);
        }

        await using var db2 = _pg.CrearContexto();
        var borrar = () => db2.Database.ExecuteSqlRawAsync(
            "DELETE FROM desembolsos.calendarios_de_desembolsos WHERE calendario_id = {0}", calendario.CalendarioId);

        await borrar.Should().ThrowAsync<Exception>();
    }
}

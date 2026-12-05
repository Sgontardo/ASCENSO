using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Tests.Calendario;

public class BecaParaPagosTests
{
    private static BecaParaPagos Beca(long version) => new(
        BecaId.Nuevo(), BecarioId.Nuevo(), Guid.NewGuid(), null,
        EstadoDeLaBeca.Activa, Dinero.Crear(1200m, "USD").Valor, PeriodoAcademico.Crear("2026-1").Valor,
        false, false, version, new DateTimeOffset(2026, 2, 20, 15, 0, 0, TimeSpan.Zero));

    [Fact]
    public void Todo_estado_de_la_beca_se_mapea_al_estado_del_calendario_con_el_mismo_nombre()
    {
        foreach (var estado in Enum.GetValues<EstadoDeLaBeca>())
            estado.ACalendario().ToString().Should().Be(estado.ToString());
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, false)]
    [InlineData(6, true)]
    public void DebeAplicar_solo_si_la_version_del_evento_es_mayor_a_la_de_la_replica(long versionDelEvento, bool esperado)
    {
        var replica = Beca(5);

        replica.DebeAplicar(versionDelEvento).Should().Be(esperado);
    }
}

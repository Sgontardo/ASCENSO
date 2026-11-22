using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Domain.Tests.Rankings;

/// <summary>HU-20: Value Objects Dinero (RD-80), Puntaje.Promedio (CA-20.1), Discrepancia y VigenciaDeListaDeEspera.</summary>
public class ValueObjectsDelRankingTests
{
    [Fact]
    public void RD_80_Dinero_ValidaNoNegativoYHastaDosDecimales_YAceptaCerosALaDerecha()
    {
        Dinero.Crear(1000m).EsExito.Should().BeTrue();
        Dinero.Crear(100.000m).Valor.Valor.Should().Be(100.00m);
        Dinero.Crear(0m).Valor.Should().Be(Dinero.Cero);
        Dinero.Crear(-1m).Error.Should().Be(Dinero.Negativo);
        Dinero.Crear(10.125m).Error.Should().Be(Dinero.DecimalesExcesivos);
    }

    [Fact]
    public void RD_80_Dinero_SumarRestarYCabeEn()
    {
        var mil = Dinero.Crear(1000m).Valor;
        var dosMil = Dinero.Crear(2000m).Valor;
        var tresMil = Dinero.Crear(3000m).Valor;

        mil.Sumar(dosMil).Should().Be(tresMil);
        Dinero.Sumar([mil, dosMil]).Should().Be(tresMil);
        tresMil.Restar(mil).Valor.Should().Be(dosMil);
        mil.Restar(dosMil).Error.Should().Be(Dinero.Negativo);
        dosMil.CabeEn(tresMil).Should().BeTrue();
        tresMil.CabeEn(dosMil).Should().BeFalse();
    }

    [Fact]
    public void CA_20_1_PuntajePromedio_CalculaYRedondeaAwayFromZero()
    {
        var p76 = Puntaje.Crear(76m).Valor;
        var p82 = Puntaje.Crear(82m).Valor;
        Puntaje.Promedio([p76, p82]).Valor.Should().Be(79.00m);

        var p85 = Puntaje.Crear(85m).Valor;
        var p60 = Puntaje.Crear(60m).Valor;
        var p70 = Puntaje.Crear(70m).Valor;
        Puntaje.Promedio([p85, p60, p70]).Valor.Should().Be(71.67m);
    }

    [Fact]
    public void Discrepancia_EntreUnoEsNull_EntreDosOMasEsMaxMenosMin_YUmbralEsEstricto()
    {
        var p80 = Puntaje.Crear(80m).Valor;
        var p60 = Puntaje.Crear(60m).Valor;
        var p85 = Puntaje.Crear(85m).Valor;
        var umbral = UmbralDeDiscrepancia.Crear(20m).Valor;

        Discrepancia.Entre([p80]).Should().BeNull();
        Discrepancia.Entre([p80, p60]).Should().Be(20.00m);
        umbral.EsSuperadoPor(20.00m).Should().BeFalse();

        Discrepancia.Entre([p85, p60]).Should().Be(25.00m);
        umbral.EsSuperadoPor(25.00m).Should().BeTrue();
    }

    [Fact]
    public void RD_85_VigenciaDeListaDeEspera_DebeSerFuturaRespectoAHoy()
    {
        var hoy = new DateOnly(2026, 11, 22);

        VigenciaDeListaDeEspera.Crear(hoy.AddDays(30), hoy).EsExito.Should().BeTrue();
        VigenciaDeListaDeEspera.Crear(hoy, hoy).Error.Should().Be(RankingErrors.VigenciaNoFutura);
        VigenciaDeListaDeEspera.Crear(hoy.AddDays(-1), hoy).Error.Should().Be(RankingErrors.VigenciaNoFutura);
    }
}

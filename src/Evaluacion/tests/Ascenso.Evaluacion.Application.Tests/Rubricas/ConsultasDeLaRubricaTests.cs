using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Rubricas;
using Ascenso.Evaluacion.Application.Rubricas.Consultas;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Rubricas;

/// <summary>HU-15 pasos 1 y 2, RD-45, RD-46.</summary>
public class ConsultasDeLaRubricaTests
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);

    private readonly ICatalogoDeCiclos _catalogo = Substitute.For<ICatalogoDeCiclos>();
    private readonly ILecturaDeRubricas _lectura = Substitute.For<ILecturaDeRubricas>();
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo = CicloId.Nuevo();

    public ConsultasDeLaRubricaTests() =>
        _catalogo.Obtener(_ciclo, Arg.Any<CancellationToken>()).Returns(new CicloDePostulacion(_ciclo, _programa, Apertura));

    private static RubricaAnteriorDto Anterior() => new(
        Guid.NewGuid(), "Congelada",
        new[] { new CriterioDto(Guid.NewGuid(), "Ensayo", "Claridad", 100m, 0m, 10m) },
        20m, 60m);

    [Fact]
    public async Task CicloSinRubricaGuardada_DevuelveUnBorradorVacio_ConLaOfertaDeCopia()
    {
        _lectura.HayRubricaAnterior(_programa, Apertura, Arg.Any<CancellationToken>()).Returns(true);

        var resultado = await new ObtenerRubricaDelCicloHandler(_catalogo, _lectura)
            .Handle(new ObtenerRubricaDelCiclo(_programa.Valor, _ciclo.Valor), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.CicloId.Should().Be(_ciclo.Valor);
        resultado.Valor.ProgramaId.Should().Be(_programa.Valor);
        resultado.Valor.Estado.Should().Be("Borrador");
        resultado.Valor.Criterios.Should().BeEmpty();
        resultado.Valor.HayRubricaAnterior.Should().BeTrue();
    }

    [Fact]
    public async Task CicloConRubrica_DevuelveLaDeLaLectura()
    {
        var guardada = new RubricaDto(_ciclo.Valor, _programa.Valor, "Vigente",
            new[] { new CriterioDto(Guid.NewGuid(), "Ensayo", "Claridad", 100m, 0m, 10m) }, 20m, null, false);
        _lectura.ObtenerRubrica(_ciclo, Arg.Any<CancellationToken>()).Returns(guardada);

        var resultado = await new ObtenerRubricaDelCicloHandler(_catalogo, _lectura)
            .Handle(new ObtenerRubricaDelCiclo(_programa.Valor, _ciclo.Valor), CancellationToken.None);

        resultado.Valor.Estado.Should().Be("Vigente");
        resultado.Valor.Criterios.Should().ContainSingle();
        resultado.Valor.HayRubricaAnterior.Should().BeFalse();
    }

    [Fact]
    public async Task RD_46_ObtenerLaRubricaDeUnCicloDeOtroPrograma_DevuelveCicloNoEncontrado()
    {
        var resultado = await new ObtenerRubricaDelCicloHandler(_catalogo, _lectura)
            .Handle(new ObtenerRubricaDelCiclo(ProgramaId.Nuevo().Valor, _ciclo.Valor), CancellationToken.None);

        resultado.Error.Should().Be(CicloErrors.NoEncontrado);
        await _lectura.DidNotReceive().ObtenerRubrica(Arg.Any<CicloId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RD_45_RubricaDelCicloAnterior_SeBuscaPorProgramaYAperturaDelCicloActual()
    {
        var anterior = Anterior();
        _lectura.ObtenerRubricaAnterior(_programa, Apertura, Arg.Any<CancellationToken>()).Returns(anterior);

        var resultado = await new ObtenerRubricaDelCicloAnteriorHandler(_catalogo, _lectura)
            .Handle(new ObtenerRubricaDelCicloAnterior(_programa.Valor, _ciclo.Valor), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().BeSameAs(anterior);
        resultado.Valor!.PuntajeMinimoDeAprobacion.Should().Be(60m);
    }

    [Fact]
    public async Task ProgramaSinRubricaAnterior_DevuelveNull()
    {
        var resultado = await new ObtenerRubricaDelCicloAnteriorHandler(_catalogo, _lectura)
            .Handle(new ObtenerRubricaDelCicloAnterior(_programa.Valor, _ciclo.Valor), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().BeNull();
    }

    [Fact]
    public async Task RD_46_RubricaAnteriorDeUnCicloInexistente_DevuelveCicloNoEncontrado()
    {
        var resultado = await new ObtenerRubricaDelCicloAnteriorHandler(_catalogo, _lectura)
            .Handle(new ObtenerRubricaDelCicloAnterior(_programa.Valor, Guid.NewGuid()), CancellationToken.None);

        resultado.Error.Should().Be(CicloErrors.NoEncontrado);
    }

    [Fact]
    public void LasConsultas_RequierenProgramaACargo_YSonConsultas()
    {
        new ObtenerRubricaDelCiclo(_programa.Valor, _ciclo.Valor).Should()
            .BeAssignableTo<IRequiereProgramaACargo>().And.BeAssignableTo<IConsulta>();
        new ObtenerRubricaDelCicloAnterior(_programa.Valor, _ciclo.Valor).Should()
            .BeAssignableTo<IRequiereProgramaACargo>().And.BeAssignableTo<IConsulta>();
    }
}

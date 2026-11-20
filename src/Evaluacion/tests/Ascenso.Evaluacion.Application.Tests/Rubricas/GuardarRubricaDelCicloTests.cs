using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Rubricas.GuardarRubrica;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Rubricas;

/// <summary>HU-15 pasos 5 a 7, FA-1, FA-4, RD-46.</summary>
public class GuardarRubricaDelCicloTests
{
    private static readonly DateTimeOffset Apertura = new(2026, 11, 10, 8, 0, 0, TimeSpan.Zero);

    private readonly ICicloDeEvaluacionRepository _ciclos = Substitute.For<ICicloDeEvaluacionRepository>();
    private readonly ICatalogoDeCiclos _catalogo = Substitute.For<ICatalogoDeCiclos>();
    private readonly ILecturaDeRubricas _lectura = Substitute.For<ILecturaDeRubricas>();
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _ciclo = CicloId.Nuevo();

    public GuardarRubricaDelCicloTests() =>
        _catalogo.Obtener(_ciclo, Arg.Any<CancellationToken>()).Returns(new CicloDePostulacion(_ciclo, _programa, Apertura));

    private GuardarRubricaDelCicloHandler Handler() => new(_ciclos, _catalogo, _lectura, new RelojFijo());

    private GuardarRubricaDelCiclo Comando(params decimal[] pesos) => new(
        _programa.Valor, _ciclo.Valor,
        pesos.Select((p, i) => new CriterioSolicitado($"Criterio {i + 1}", "Descripción", p, 0m, 10m)).ToList(),
        20m, null);

    [Fact]
    public async Task CicloSinCicloDeEvaluacion_LoAbreConLaAperturaDelCatalogo_YLoAgrega()
    {
        CicloDeEvaluacion? agregado = null;
        _ciclos.Agregar(Arg.Do<CicloDeEvaluacion>(c => agregado = c));

        var resultado = await Handler().Handle(Comando(40m, 40m, 20m), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        agregado.Should().NotBeNull();
        agregado!.Id.Should().Be(_ciclo);
        agregado.ProgramaId.Should().Be(_programa);
        agregado.AperturaDelCiclo.Should().Be(Apertura);
        agregado.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
        agregado.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<RubricaGuardada>();

        resultado.Valor.Estado.Should().Be("Vigente");
        resultado.Valor.Criterios.Select(c => c.Peso).Should().Equal(40m, 40m, 20m);
        resultado.Valor.UmbralDeDiscrepancia.Should().Be(20m);
    }

    [Fact]
    public async Task CicloDeEvaluacionExistente_NoSeVuelveACrear()
    {
        var existente = CicloDeEvaluacion.Abrir(_ciclo, _programa, Apertura);
        _ciclos.Obtener(_ciclo, Arg.Any<CancellationToken>()).Returns(existente);

        var resultado = await Handler().Handle(Comando(40m, 40m, 20m), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        _ciclos.DidNotReceive().Agregar(Arg.Any<CicloDeEvaluacion>());
        existente.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
    }

    [Fact]
    public async Task CicloInexistente_DevuelveCicloNoEncontrado()
    {
        _catalogo.Obtener(_ciclo, Arg.Any<CancellationToken>()).Returns((CicloDePostulacion?)null);

        var resultado = await Handler().Handle(Comando(40m, 40m, 20m), CancellationToken.None);

        resultado.Error.Should().Be(CicloErrors.NoEncontrado);
        await _ciclos.DidNotReceive().Obtener(Arg.Any<CicloId>(), Arg.Any<CancellationToken>());
        _ciclos.DidNotReceive().Agregar(Arg.Any<CicloDeEvaluacion>());
    }

    [Fact]
    public async Task RD_46_CicloDeOtroPrograma_DevuelveCicloNoEncontrado_SinTocarElRepositorio()
    {
        _catalogo.Obtener(_ciclo, Arg.Any<CancellationToken>())
            .Returns(new CicloDePostulacion(_ciclo, ProgramaId.Nuevo(), Apertura));

        var resultado = await Handler().Handle(Comando(40m, 40m, 20m), CancellationToken.None);

        resultado.Error.Should().Be(CicloErrors.NoEncontrado);
        await _ciclos.DidNotReceive().Obtener(Arg.Any<CicloId>(), Arg.Any<CancellationToken>());
        _ciclos.DidNotReceive().Agregar(Arg.Any<CicloDeEvaluacion>());
    }

    [Fact]
    public async Task CA_15_2_PesosQueNoSumanCien_PropagaElError_YNoAgregaElCiclo()
    {
        var resultado = await Handler().Handle(Comando(40m, 40m, 15m), CancellationToken.None);

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoPesosNoSumanCien);
        resultado.Error.Descripcion.Should().EndWith("Suma actual: 95%");
        _ciclos.DidNotReceive().Agregar(Arg.Any<CicloDeEvaluacion>());
    }

    [Fact]
    public async Task CA_15_5_RubricaCongelada_PropagaElError()
    {
        var existente = CicloDeEvaluacion.Abrir(_ciclo, _programa, Apertura);
        existente.GuardarRubrica(new DefinicionDeRubrica(
            new[] { new DefinicionDeCriterio("Ensayo", "Descripción", 100m, 0m, 10m) }, 20m, null), RelojFijo.Momento);
        existente.RegistrarAsignacion(FechaLimite.Crear(RelojFijo.Momento.AddDays(15), RelojFijo.Momento).Valor, RelojFijo.Momento);
        existente.LimpiarEventos();
        _ciclos.Obtener(_ciclo, Arg.Any<CancellationToken>()).Returns(existente);

        var resultado = await Handler().Handle(Comando(40m, 40m, 20m), CancellationToken.None);

        resultado.Error.Codigo.Should().Be(RubricaErrors.CodigoCongelada);
        existente.Rubrica.Criterios.Should().ContainSingle();
        existente.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task LaRespuesta_IndicaSiHayRubricaAnterior()
    {
        _lectura.HayRubricaAnterior(_programa, Apertura, Arg.Any<CancellationToken>()).Returns(true);

        var resultado = await Handler().Handle(Comando(100m), CancellationToken.None);

        resultado.Valor.HayRubricaAnterior.Should().BeTrue();
    }

    [Fact]
    public void ElComando_RequiereProgramaACargo_YEsUnComando()
    {
        var comando = Comando(100m);

        comando.Should().BeAssignableTo<IRequiereProgramaACargo>().Which.ProgramaId.Should().Be(_programa.Valor);
        comando.Should().BeAssignableTo<IComando>();
    }
}

public class GuardarRubricaDelCicloValidatorTests
{
    private readonly GuardarRubricaDelCicloValidator _validador = new();

    private static GuardarRubricaDelCiclo Valido(
        IReadOnlyList<CriterioSolicitado>? criterios = null, decimal? umbral = 20m) => new(
        Guid.NewGuid(), Guid.NewGuid(),
        criterios ?? new[] { new CriterioSolicitado("Ensayo", "Descripción", 100m, 0m, 10m) },
        umbral, null);

    [Fact]
    public void ComandoCompleto_EsValido() => _validador.Validate(Valido()).IsValid.Should().BeTrue();

    [Fact]
    public void SinIdsDeProgramaOCiclo_EsInvalido() =>
        _validador.Validate(Valido() with { ProgramaId = Guid.Empty, CicloId = Guid.Empty })
            .Errors.Should().HaveCount(2);

    [Fact]
    public void SinListaDeCriterios_EsInvalido() =>
        _validador.Validate(Valido() with { Criterios = null }).IsValid.Should().BeFalse();

    [Fact]
    public void SinUmbral_EsInvalido() =>
        _validador.Validate(Valido(umbral: null)).IsValid.Should().BeFalse();

    [Fact]
    public void NombreODescripcionDemasiadoLargos_SonInvalidos()
    {
        var criterio = new CriterioSolicitado(new string('a', 101), new string('b', 1001), 100m, 0m, 10m);

        _validador.Validate(Valido(new[] { criterio })).Errors.Should().HaveCount(2);
    }

    [Fact]
    public void NombreVacio_NoLoRechazaElValidador_SinoElDominio() =>
        _validador.Validate(Valido(new[] { new CriterioSolicitado("", null, 100m, 0m, 10m) }))
            .IsValid.Should().BeTrue();
}

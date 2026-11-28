using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Registrar;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using FluentValidation.TestHelper;
using NSubstitute;
using static Ascenso.Evaluacion.Application.Tests.MisEvaluaciones.EscenarioDelEvaluador;

namespace Ascenso.Evaluacion.Application.Tests.MisEvaluaciones;

/// <summary>
/// HU-18: comandos GuardarBorradorDeEvaluacion y EnviarEvaluacion (FA-1, CA-18.1, CA-18.3, RD-56, RD-63, RD-67, RD-70).
/// </summary>
public class RegistrarEvaluacionTests
{
    private readonly EscenarioDelEvaluador _e = new();

    private GuardarBorradorDeEvaluacionHandler Borrador() => new(_e.Evaluaciones, _e.Ciclos, _e.Evaluador, new RelojFijo());

    private EnviarEvaluacionHandler Envio()
    {
        _e.Lectura.UnaDelEvaluador(_e.Evaluador.Id, Arg.Any<EvaluacionId>(), Arg.Any<CancellationToken>())
            .Returns(ci => _e.Todas
                .Where(e => e.EvaluadorId == _e.Evaluador.Id && e.Id == ci.Arg<EvaluacionId>())
                .Select(e => _e.Fila(e))
                .FirstOrDefault());

        return new EnviarEvaluacionHandler(
            _e.Evaluaciones, _e.Ciclos, _e.Lectura, _e.LecturaDeRevision, _e.Rankings,
            new PreparacionDeLaConsolidacion(_e.CatalogoDeCiclos, _e.Postulaciones, _e.Condiciones),
            new ServicioDeConsolidacion(), new PoliticaDeLineaDeCorte(), _e.Evaluador, new RelojFijo());
    }

    private NotaSolicitada Nota(decimal? puntuacion, string? comentario) => new(_e.Merito.Valor, puntuacion, comentario);

    // ── Borrador ──

    [Fact]
    public async Task FA_1_GuardarBorrador_DejaLaEvaluacionEnBorradorConLasNotas()
    {
        var evaluacion = _e.Declarada();

        var resultado = await Borrador().Handle(
            new GuardarBorradorDeEvaluacion(evaluacion.Id.Valor, new[] { Nota(7m, null) }), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().BeEquivalentTo(new NotasDeMiEvaluacionDto(
            evaluacion.Id.Valor, "EnBorrador", new[] { new NotaDto(_e.Merito.Valor, 7m, null) }, null, Ahora, null));
        evaluacion.Estado.Should().Be(EstadoEvaluacion.EnBorrador);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task ElComentarioEnBlanco_SeTrataComoAusente(string comentario)
    {
        var evaluacion = _e.Declarada();

        await Borrador().Handle(new GuardarBorradorDeEvaluacion(evaluacion.Id.Valor, new[] { Nota(7m, comentario) }), default);

        evaluacion.Notas.Single().Comentario.Should().BeNull();
    }

    [Fact]
    public async Task ElComentarioSeGuardaRecortado()
    {
        var evaluacion = _e.Declarada();

        await Borrador().Handle(new GuardarBorradorDeEvaluacion(evaluacion.Id.Valor, new[] { Nota(7m, "  Bien  ") }), default);

        evaluacion.Notas.Single().Comentario!.Texto.Should().Be("Bien");
    }

    // ── Envío ──

    [Fact]
    public async Task CA_18_1_Enviar_DevuelveElPuntajeYLaFecha()
    {
        var evaluacion = _e.Declarada(EstadoEvaluacion.EnBorrador);

        var resultado = await Envio().Handle(
            new EnviarEvaluacion(evaluacion.Id.Valor, new[] { Nota(7.6m, "Buen promedio") }), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().Be(new EvaluacionEnviadaDto(evaluacion.Id.Valor, "Enviada", 76.00m, Ahora));
        evaluacion.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<EvaluacionEnviada>();
    }

    [Fact]
    public async Task CA_18_2_EnvioSinComentario_SeRechaza()
    {
        var evaluacion = _e.Declarada();

        var resultado = await Envio().Handle(new EnviarEvaluacion(evaluacion.Id.Valor, new[] { Nota(7m, " ") }), default);

        resultado.Error.Codigo.Should().Be(EvaluacionErrors.CodigoNotasIncompletas);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Asignada);
    }

    [Fact]
    public async Task CA_18_3_FueraDeRango_SePropagaElErrorDelAgregado()
    {
        var evaluacion = _e.Declarada();

        var resultado = await Envio().Handle(new EnviarEvaluacion(evaluacion.Id.Valor, new[] { Nota(12m, "x") }), default);

        resultado.Error.Codigo.Should().Be(EvaluacionErrors.CodigoPuntuacionFueraDeRango);
    }

    [Fact]
    public async Task RD_63_SinDeclaracion_SeRechaza()
    {
        var resultado = await Envio().Handle(
            new EnviarEvaluacion(_e.Evaluacion.Id.Valor, new[] { Nota(7m, "x") }), default);

        resultado.Error.Should().Be(EvaluacionErrors.DeclaracionPendienteParaEvaluar);
    }

    [Fact]
    public async Task CA_18_5_Enviada_NoAdmiteUnBorrador()
    {
        var evaluacion = _e.Declarada();
        await Envio().Handle(new EnviarEvaluacion(evaluacion.Id.Valor, new[] { Nota(7m, "x") }), default);

        var resultado = await Borrador().Handle(
            new GuardarBorradorDeEvaluacion(evaluacion.Id.Valor, new[] { Nota(2m, "y") }), default);

        resultado.Error.Should().Be(EvaluacionErrors.YaEnviada);
    }

    // ── Alcance y bloqueos ──

    [Fact]
    public async Task RD_56_EvaluacionAjenaOInexistente_NoSeEncuentra_YNoCambia()
    {
        var ajena = _e.Nueva(UsuarioId.Nuevo(), EstadoEvaluacion.Asignada,
            declaracion: DeclaracionDeConflicto.SinConflicto(Ahora));

        var borrador = await Borrador().Handle(new GuardarBorradorDeEvaluacion(ajena.Id.Valor, new[] { Nota(7m, "x") }), default);
        var envio = await Envio().Handle(new EnviarEvaluacion(Guid.NewGuid(), new[] { Nota(7m, "x") }), default);

        borrador.Error.Should().Be(EvaluacionErrors.NoEncontrado);
        envio.Error.Should().Be(EvaluacionErrors.NoEncontrado);
        ajena.Estado.Should().Be(EstadoEvaluacion.Asignada);
        ajena.Notas.Should().BeEmpty();
    }

    [Fact]
    public async Task RD_70_LaEvaluacionSeTomaParaModificar_YElCicloConElPeriodoBloqueado()
    {
        var evaluacion = _e.Declarada();

        await Envio().Handle(new EnviarEvaluacion(evaluacion.Id.Valor, new[] { Nota(7m, "x") }), default);

        await _e.Evaluaciones.Received(1).ObtenerParaModificar(evaluacion.Id, Arg.Any<CancellationToken>());
        await _e.Ciclos.Received(1).ObtenerConPeriodoBloqueado(_e.CicloId, Arg.Any<CancellationToken>());
        await _e.Evaluaciones.DidNotReceive().ObtenerPorId(Arg.Any<EvaluacionId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SinCicloDeEvaluacion_LaEvaluacionNoSeEncuentra()
    {
        var evaluacion = _e.Declarada();
        _e.Ciclos.ObtenerConPeriodoBloqueado(_e.CicloId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<Ascenso.Evaluacion.Domain.Ciclos.CicloDeEvaluacion?>(null));

        var resultado = await Envio().Handle(new EnviarEvaluacion(evaluacion.Id.Valor, new[] { Nota(7m, "x") }), default);

        resultado.Error.Should().Be(EvaluacionErrors.NoEncontrado);
    }

    // ── Validador (400, RD-67) ──

    private static readonly Guid Criterio = Guid.NewGuid();

    [Fact]
    public void Validador_AceptaUnaSolicitudCorrecta()
    {
        new EnviarEvaluacionValidator()
            .TestValidate(new EnviarEvaluacion(Guid.NewGuid(), new[] { new NotaSolicitada(Criterio, 7.25m, "Bien") }))
            .ShouldNotHaveAnyValidationErrors();
    }

    public static TheoryData<string, GuardarBorradorDeEvaluacion> Invalidas => new()
    {
        { "id vacío", new(Guid.Empty, Array.Empty<NotaSolicitada>()) },
        { "sin notas", new(Guid.NewGuid(), null) },
        { "criterio vacío", new(Guid.NewGuid(), new[] { new NotaSolicitada(Guid.Empty, 1m, "x") }) },
        { "criterio repetido", new(Guid.NewGuid(), new[] { new NotaSolicitada(Criterio, 1m, "x"), new NotaSolicitada(Criterio, 2m, "y") }) },
        { "negativa", new(Guid.NewGuid(), new[] { new NotaSolicitada(Criterio, -1m, "x") }) },
        { "tres decimales", new(Guid.NewGuid(), new[] { new NotaSolicitada(Criterio, 7.125m, "x") }) },
        { "comentario largo", new(Guid.NewGuid(), new[] { new NotaSolicitada(Criterio, 7m, new string('a', 2001)) }) }
    };

    [Theory]
    [MemberData(nameof(Invalidas))]
    public void Validador_RechazaSolicitudesMalFormadas(string caso, GuardarBorradorDeEvaluacion solicitud)
    {
        new GuardarBorradorDeEvaluacionValidator().TestValidate(solicitud).IsValid.Should().BeFalse(caso);
    }

    [Fact]
    public void Validador_AceptaUnComentarioDe2000Caracteres()
    {
        new GuardarBorradorDeEvaluacionValidator()
            .TestValidate(new GuardarBorradorDeEvaluacion(Guid.NewGuid(),
                new[] { new NotaSolicitada(Criterio, null, new string('a', 2000)) }))
            .ShouldNotHaveAnyValidationErrors();
    }
}

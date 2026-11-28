using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Consultas;
using Ascenso.Evaluacion.Application.Rubricas;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using NSubstitute;
using static Ascenso.Evaluacion.Application.Tests.MisEvaluaciones.EscenarioDelEvaluador;

namespace Ascenso.Evaluacion.Application.Tests.MisEvaluaciones;

/// <summary>HU-17: bandeja, detalle y expediente del evaluador (CA-17.1, CA-17.2, RD-56, RD-60).</summary>
public class ConsultasDelEvaluadorTests
{
    private readonly EscenarioDelEvaluador _e = new();

    private ObtenerMiBandejaHandler Bandeja() => new(_e.Lectura, _e.Postulaciones, _e.Evaluador, new RelojFijo());
    private ObtenerMiEvaluacionHandler Detalle() => new(_e.Lectura, _e.Postulaciones, _e.Evaluador, new RelojFijo());
    private ObtenerExpedienteDeMiEvaluacionHandler Expediente() => new(_e.Lectura, _e.Expedientes, _e.Rubricas, _e.Evaluador);

    private static readonly RubricaDto Rubrica = new(Guid.NewGuid(), Guid.NewGuid(), "Congelada",
        new[] { new CriterioDto(Guid.NewGuid(), "Mérito", "Promedio", 100m, 0m, 10m) }, 20m, null, false);

    private void ConFila(EvaluacionDelEvaluador fila) =>
        _e.Lectura.UnaDelEvaluador(_e.Evaluador.Id, fila.EvaluacionId, Arg.Any<CancellationToken>()).Returns(fila);

    // ── Bandeja ──

    [Fact]
    public async Task RD_60_LaBandeja_MuestraNombreUniversidadYCarrera_ConElEstadoDeLaDeclaracion()
    {
        var otroPrograma = ProgramaId.Nuevo();
        var otroCiclo = CicloId.Nuevo();
        var otraPostulacion = PostulacionId.Nuevo();
        _e.Postulaciones.ObtenerEnEvaluacion(otroCiclo, Arg.Any<CancellationToken>()).Returns(new[]
        {
            new PostulacionEnEvaluacion(otraPostulacion, PostulanteId.Nuevo(), otroCiclo, otroPrograma, "José Silva",
                Ahora, "USB", "Medicina")
        });
        _e.Lectura.DelEvaluador(_e.Evaluador.Id, Arg.Any<CancellationToken>()).Returns(new[]
        {
            _e.Fila(_e.Evaluacion),
            new EvaluacionDelEvaluador(EvaluacionId.Nuevo(), otroPrograma, otroCiclo, otraPostulacion,
                EstadoEvaluacion.EnBorrador, false, Ahora.AddDays(-1), Limite, false)
        });

        var bandeja = (await Bandeja().Handle(new ObtenerMiBandeja(), default)).Valor;

        bandeja.Should().HaveCount(2);
        bandeja[0].Should().BeEquivalentTo(new
        {
            EvaluacionId = _e.Evaluacion.Id.Valor, PostulacionId = _e.Postulacion.Valor,
            NombreDelPostulante = "María Rodríguez", Universidad = "UCAB", Carrera = "Ingeniería Informática",
            Estado = "Asignada", Declaracion = EstadoDeLaDeclaracion.Pendiente, PuedeVerExpediente = false,
            FechaLimiteDeRevision = (DateTimeOffset?)Limite
        });
        bandeja[1].Should().BeEquivalentTo(new
        {
            ProgramaId = otroPrograma.Valor, NombreDelPostulante = "José Silva", Universidad = "USB",
            Estado = "EnBorrador", Declaracion = EstadoDeLaDeclaracion.SinConflicto, PuedeVerExpediente = true
        });
    }

    [Fact]
    public async Task LaBandeja_ConsultaElCatalogoUnaVezPorCiclo()
    {
        var segunda = _e.Nueva(_e.Evaluador.Id, EstadoEvaluacion.Asignada);
        _e.Lectura.DelEvaluador(_e.Evaluador.Id, Arg.Any<CancellationToken>())
            .Returns(new[] { _e.Fila(_e.Evaluacion), _e.Fila(segunda) });

        await Bandeja().Handle(new ObtenerMiBandeja(), default);

        await _e.Postulaciones.Received(1).ObtenerEnEvaluacion(_e.CicloId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task UnaPostulacionQueYaNoEstaEnElCatalogo_SeMuestraSinDatosDelPostulante()
    {
        _e.Postulaciones.ObtenerEnEvaluacion(_e.CicloId, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<PostulacionEnEvaluacion>());
        _e.Lectura.DelEvaluador(_e.Evaluador.Id, Arg.Any<CancellationToken>()).Returns(new[] { _e.Fila(_e.Evaluacion) });

        var bandeja = (await Bandeja().Handle(new ObtenerMiBandeja(), default)).Valor;

        bandeja.Single().NombreDelPostulante.Should().BeEmpty();
    }

    // ── Adicional en la bandeja (HU-22 RD-91) ──

    private static EvaluacionDelEvaluador FilaAdicional(
        PostulacionId postulacion, EstadoEvaluacion estado, DateTimeOffset? fechaPropia) => new(
        EvaluacionId.Nuevo(), ProgramaId.Nuevo(), CicloId.Nuevo(), postulacion, estado,
        false, Ahora.AddDays(-1), Limite, RevisionCerrada: true,
        EsAdicional: true, FechaLimiteAdicional: fechaPropia);

    [Fact]
    public async Task RD_91_LaAdicional_MuestraSuFechaLimitePropiaYNoLaDelCiclo()
    {
        var fechaPropia = Ahora.AddDays(3);
        _e.Lectura.DelEvaluador(_e.Evaluador.Id, Arg.Any<CancellationToken>())
            .Returns(new[] { FilaAdicional(_e.Postulacion, EstadoEvaluacion.Asignada, fechaPropia) });

        var dto = (await Bandeja().Handle(new ObtenerMiBandeja(), default)).Valor.Single();

        dto.EsAdicional.Should().BeTrue();
        dto.FechaLimiteAdicional.Should().Be(fechaPropia);
        dto.FechaLimiteDeRevision.Should().Be(fechaPropia, "el campo de fecha presenta la fecha aplicable");
        dto.PuedeActuar.Should().BeTrue();
    }

    [Fact]
    public async Task RD_94_LaAdicionalVencida_SeMuestraPeroNoAdmiteAccion()
    {
        _e.Lectura.DelEvaluador(_e.Evaluador.Id, Arg.Any<CancellationToken>())
            .Returns(new[] { FilaAdicional(_e.Postulacion, EstadoEvaluacion.EnBorrador, Ahora.AddDays(-1)) });

        var dto = (await Bandeja().Handle(new ObtenerMiBandeja(), default)).Valor.Single();

        dto.EsAdicional.Should().BeTrue();
        dto.PuedeActuar.Should().BeFalse();
    }

    [Fact]
    public async Task LaAdicionalEnviada_NoAdmiteAccion()
    {
        _e.Lectura.DelEvaluador(_e.Evaluador.Id, Arg.Any<CancellationToken>())
            .Returns(new[] { FilaAdicional(_e.Postulacion, EstadoEvaluacion.Enviada, Ahora.AddDays(3)) });

        var dto = (await Bandeja().Handle(new ObtenerMiBandeja(), default)).Valor.Single();

        dto.PuedeActuar.Should().BeFalse();
    }

    [Fact]
    public async Task LaOrdinaria_ConservaEsAdicionalFalsoYPuedeActuar()
    {
        _e.Lectura.DelEvaluador(_e.Evaluador.Id, Arg.Any<CancellationToken>()).Returns(new[] { _e.Fila(_e.Evaluacion) });

        var dto = (await Bandeja().Handle(new ObtenerMiBandeja(), default)).Valor.Single();

        dto.EsAdicional.Should().BeFalse();
        dto.FechaLimiteAdicional.Should().BeNull();
        dto.PuedeActuar.Should().BeTrue();
    }

    // ── Detalle ──

    [Fact]
    public async Task ElDetalle_DeUnaEvaluacionPropia_IndicaSiPuedeVerElExpediente()
    {
        ConFila(_e.Fila(_e.Evaluacion));

        var detalle = await Detalle().Handle(new ObtenerMiEvaluacion(_e.Evaluacion.Id.Valor), default);

        detalle.Valor.PuedeVerExpediente.Should().BeFalse();
        detalle.Valor.Carrera.Should().Be("Ingeniería Informática");
    }

    [Fact]
    public async Task RD_56_ElDetalle_DeUnaEvaluacionAjenaOInexistente_NoSeEncuentra() =>
        (await Detalle().Handle(new ObtenerMiEvaluacion(Guid.NewGuid()), default))
            .Error.Should().Be(EvaluacionErrors.NoEncontrado);

    // ── Expediente ──

    [Fact]
    public async Task CA_17_1_SinDeclaracion_NoSeEntregaElExpediente_NiSeConsultaAlArea1()
    {
        ConFila(_e.Fila(_e.Evaluacion));

        var resultado = await Expediente().Handle(new ObtenerExpedienteDeMiEvaluacion(_e.Evaluacion.Id.Valor), default);

        resultado.Error.Should().Be(EvaluacionErrors.DeclaracionPendiente);
        await _e.Expedientes.DidNotReceiveWithAnyArgs().Obtener(default);
        await _e.Rubricas.DidNotReceiveWithAnyArgs().ObtenerRubrica(default);
    }

    [Fact]
    public async Task CA_17_2_ConDeclaracionSinConflicto_EntregaElExpedienteYLaRubrica()
    {
        var declarada = _e.Nueva(_e.Evaluador.Id, EstadoEvaluacion.Asignada,
            declaracion: DeclaracionDeConflicto.SinConflicto(Ahora));
        ConFila(_e.Fila(declarada));
        var expediente = new ExpedienteDeEvaluacion(_e.Postulacion,
            new[] { new DatoDelExpediente("Promedio", "18,5") },
            new[] { new DocumentoDelExpediente("Constancia de notas", "pdf", "https://almacenamiento/notas.pdf") });
        _e.Expedientes.Obtener(_e.Postulacion, Arg.Any<CancellationToken>()).Returns(expediente);
        _e.Rubricas.ObtenerRubrica(_e.CicloId, Arg.Any<CancellationToken>()).Returns(Rubrica);

        var resultado = await Expediente().Handle(new ObtenerExpedienteDeMiEvaluacion(declarada.Id.Valor), default);

        resultado.Valor.EvaluacionId.Should().Be(declarada.Id.Valor);
        resultado.Valor.Expediente.Should().BeEquivalentTo(new
        {
            PostulacionId = _e.Postulacion.Valor, Datos = expediente.Datos, Documentos = expediente.Documentos
        });
        resultado.Valor.Rubrica.Should().Be(Rubrica);
    }

    [Fact]
    public async Task ConConflicto_ElExpedienteSeRechazaPorAnulada()
    {
        var anulada = _e.Nueva(_e.Evaluador.Id, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto,
            DeclaracionDeConflicto.ConConflicto(CausaDeConflicto.Parentesco, Justificacion.Crear("x").Valor, Ahora));
        ConFila(_e.Fila(anulada));

        (await Expediente().Handle(new ObtenerExpedienteDeMiEvaluacion(anulada.Id.Valor), default))
            .Error.Should().Be(EvaluacionErrors.Anulada);
    }

    [Fact]
    public async Task RD_56_ElExpedienteDeUnaEvaluacionAjena_NoSeEncuentra() =>
        (await Expediente().Handle(new ObtenerExpedienteDeMiEvaluacion(Guid.NewGuid()), default))
            .Error.Should().Be(EvaluacionErrors.NoEncontrado);

    [Fact]
    public async Task ElArea1SinExpediente_RespondeExpedienteNoEncontrado()
    {
        var declarada = _e.Nueva(_e.Evaluador.Id, EstadoEvaluacion.Asignada,
            declaracion: DeclaracionDeConflicto.SinConflicto(Ahora));
        ConFila(_e.Fila(declarada));

        (await Expediente().Handle(new ObtenerExpedienteDeMiEvaluacion(declarada.Id.Valor), default))
            .Error.Should().Be(EvaluacionErrors.ExpedienteNoEncontrado);
    }

    // ── Notas propias (HU-18) ──

    private void ConExpediente(EvaluacionDelEvaluador fila)
    {
        ConFila(fila);
        _e.Expedientes.Obtener(_e.Postulacion, Arg.Any<CancellationToken>()).Returns(new ExpedienteDeEvaluacion(
            _e.Postulacion, Array.Empty<DatoDelExpediente>(), Array.Empty<DocumentoDelExpediente>()));
        _e.Rubricas.ObtenerRubrica(_e.CicloId, Arg.Any<CancellationToken>()).Returns(Rubrica);
    }

    [Fact]
    public async Task FA_1_ElExpediente_DevuelveElBorradorGuardado()
    {
        var borrador = _e.Declarada(EstadoEvaluacion.EnBorrador);
        ConExpediente(_e.Fila(borrador));
        var notas = new NotasDeMiEvaluacionDto(borrador.Id.Valor, "EnBorrador",
            new[] { new NotaDto(_e.Merito.Valor, 7m, null) }, null, Ahora, null);
        _e.Lectura.NotasDe(_e.Evaluador.Id, borrador.Id, Arg.Any<CancellationToken>()).Returns(notas);

        var resultado = await Expediente().Handle(new ObtenerExpedienteDeMiEvaluacion(borrador.Id.Valor), default);

        resultado.Valor.MiEvaluacion.Should().Be(notas);
    }

    [Fact]
    public async Task UnaEnviada_DevuelveSuPuntaje()
    {
        var enviada = _e.Declarada(EstadoEvaluacion.Enviada);
        ConExpediente(_e.Fila(enviada));
        _e.Lectura.NotasDe(_e.Evaluador.Id, enviada.Id, Arg.Any<CancellationToken>()).Returns(
            new NotasDeMiEvaluacionDto(enviada.Id.Valor, "Enviada",
                new[] { new NotaDto(_e.Merito.Valor, 7.6m, "Bien") }, 76.00m, null, Ahora));

        var resultado = await Expediente().Handle(new ObtenerExpedienteDeMiEvaluacion(enviada.Id.Valor), default);

        resultado.Valor.MiEvaluacion!.Puntaje.Should().Be(76.00m);
    }

    [Fact]
    public async Task RD_69_LasNotasSePidenSoloConElEvaluadorDelToken()
    {
        var propia = _e.Declarada(EstadoEvaluacion.EnBorrador);
        ConExpediente(_e.Fila(propia));

        await Expediente().Handle(new ObtenerExpedienteDeMiEvaluacion(propia.Id.Valor), default);

        await _e.Lectura.Received(1).NotasDe(_e.Evaluador.Id, propia.Id, Arg.Any<CancellationToken>());
        await _e.Lectura.DidNotReceive().NotasDe(
            Arg.Is<UsuarioId>(u => u != _e.Evaluador.Id), Arg.Any<EvaluacionId>(), Arg.Any<CancellationToken>());
    }
}

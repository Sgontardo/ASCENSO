using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Comportamientos;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Registrar;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.MisEvaluaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// HU-22 decisión 5: el envío de la evaluación adicional recalcula y resuelve en una sola transacción
/// (CA-22.1, RD-95), sin guardado prematuro y con una lectura inicial AsNoTracking.
/// </summary>
public class EnvioDeEvaluacionAdicionalTests
{
    private static readonly DateTimeOffset Ahora = RelojFijo.Momento;

    private readonly Escenario _e = new();

    [Fact]
    public async Task CA_22_1_Y_RD_95_EnviarAdicional_RecalculaResuelveYNoAlertaLaResuelta()
    {
        var resultado = await _e.Enviar();

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Estado.Should().Be("Enviada");
        resultado.Valor.Puntaje.Should().Be(70.00m);

        var posicion = _e.Posicion;
        posicion.PuntajeConsolidado.Valor.Should().Be(71.67m);
        posicion.TieneDiscrepanciaSinResolver.Should().BeFalse();
        posicion.Discrepancia!.FormaDeResolucion.Should().Be(Discrepancia.FormaEvaluacionAdicional);

        var resuelta = _e.Ranking.EventosPendientes.OfType<DiscrepanciaResuelta>().Should().ContainSingle().Subject;
        resuelta.EvaluacionAdicionalId.Should().Be(_e.Adicional.Id);
        resuelta.ActorId.Should().Be(_e.Evaluador.Id);

        var consolidado = _e.Ranking.EventosPendientes.OfType<RankingConsolidado>().Should().ContainSingle().Subject;
        consolidado.CantidadDeDiscrepancias.Should().Be(0);
        consolidado.Discrepancias.Should().BeEmpty();
        _e.Ranking.EventosPendientes.OfType<DiscrepanciaDetectada>().Should().BeEmpty();
    }

    [Fact]
    public async Task LecturaInicialSinTracking_AntesDeConsultarLasAreasYDeBloquear()
    {
        await _e.Enviar();

        Received.InOrder(() =>
        {
            _e.Lectura.UnaDelEvaluador(_e.Evaluador.Id, _e.Adicional.Id, Arg.Any<CancellationToken>());
            _e.Postulaciones.ObtenerEnEvaluacion(_e.CicloId, Arg.Any<CancellationToken>());
            _e.Condiciones.ObtenerDelCiclo(
                _e.Programa, _e.CicloId, Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>());
        });
        Received.InOrder(() =>
        {
            _e.Lectura.UnaDelEvaluador(_e.Evaluador.Id, _e.Adicional.Id, Arg.Any<CancellationToken>());
            _e.Evaluaciones.ObtenerParaModificar(_e.Adicional.Id, Arg.Any<CancellationToken>());
            _e.Ciclos.ObtenerParaModificar(_e.CicloId, Arg.Any<CancellationToken>());
            _e.LecturaDeRevision.EvaluacionesDelCiclo(_e.CicloId, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task CierraConUnSoloCommit_YNoGuardaAntesDeRecalcular()
    {
        var unidad = Substitute.For<IUnidadDeTrabajo>();
        var transaccion = Substitute.For<ITransaccion>();
        unidad.IniciarTransaccionAsync(Arg.Any<CancellationToken>()).Returns(transaccion);

        var comando = new EnviarEvaluacion(_e.Adicional.Id.Valor, [_e.Nota(7m, "Bien")]);
        var comportamiento = new TransaccionBehavior<EnviarEvaluacion, Result<EvaluacionEnviadaDto>>(unidad);
        var resultado = await comportamiento.Handle(comando, () => _e.Enviar(), default);

        resultado.EsExito.Should().BeTrue();
        await unidad.Received(1).ConfirmarAsync(Arg.Any<CancellationToken>());
        await transaccion.Received(1).CompletarAsync(Arg.Any<CancellationToken>());
        _e.Evaluaciones.DidNotReceive().Agregar(Arg.Any<Evaluacion>());
    }

    [Fact]
    public async Task FalloExterno_NoMutaLaEvaluacionNiTomaBloqueos()
    {
        _e.CondicionesFalla();

        var resultado = await _e.Enviar();

        resultado.Error.Should().Be(RankingErrors.CondicionesNoDisponibles("Área 3 no responde"));
        _e.Adicional.Estado.Should().Be(EstadoEvaluacion.EnBorrador);
        _e.Adicional.Puntaje.Should().BeNull();
        await _e.Evaluaciones.DidNotReceive()
            .ObtenerParaModificar(Arg.Any<EvaluacionId>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdicionalVencida_SeRechazaSinTocarElRanking()
    {
        var vencida = _e.AdicionalVencida(LimitePropio: Ahora.AddDays(-1));

        var resultado = await _e.Enviar(vencida);

        resultado.Error.Should().Be(EvaluacionErrors.AdicionalVencida);
        vencida.Estado.Should().Be(EstadoEvaluacion.EnBorrador);
        _e.Ranking.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public async Task AdicionalDeOtroEvaluador_NoSeEncuentra()
    {
        var ajena = Evaluacion.Restaurar(
            EvaluacionId.Nuevo(), _e.CicloId, _e.Programa, _e.Postulacion, UsuarioId.Nuevo(),
            EstadoEvaluacion.EnBorrador, _e.Postulante,
            declaracion: DeclaracionDeConflicto.SinConflicto(Ahora.AddDays(-1)), esAdicional: true,
            fechaLimiteAdicional: FechaLimite.Crear(Ahora.AddDays(7), Ahora.AddDays(-30)).Valor);

        var resultado = await _e.Enviar(ajena);

        resultado.Error.Should().Be(EvaluacionErrors.NoEncontrado);
        _e.Ranking.EventosPendientes.Should().BeEmpty();
    }

    private sealed class Escenario
    {
        public static readonly DateTimeOffset Ahora = RelojFijo.Momento;

        public Escenario()
        {
            Ciclo = CicloDeEvaluacion.Abrir(CicloId, Programa, Ahora.AddDays(-20));
            Ciclo.GuardarRubrica(new DefinicionDeRubrica(
                [new DefinicionDeCriterio("Mérito", "Promedio", 100m, 0m, 10m)], 20m, null), Ahora);
            Ciclo.RegistrarAsignacion(FechaLimite.Crear(Ahora.AddDays(15), Ahora).Valor, Ahora);
            Ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora.AddDays(1)).EsExito
                .Should().BeTrue();
            Ciclo.LimpiarEventos();

            Adicional = Evaluacion.Restaurar(
                EvaluacionId.Nuevo(), CicloId, Programa, Postulacion, Evaluador.Id, EstadoEvaluacion.EnBorrador,
                Postulante, declaracion: DeclaracionDeConflicto.SinConflicto(Ahora.AddDays(-1)),
                notas: [new NotaDeCriterio(Merito, 6m, Comentario.Crear("Borrador").Valor)],
                esAdicional: true, fechaLimiteAdicional: FechaLimite.Crear(Ahora.AddDays(7), Ahora.AddDays(-2)).Valor);

            Ranking = Ranking.Consolidar(
                Ciclo, [Entrada(85m, 60m)], new CondicionesDeOtorgamiento(2, Dinero.Crear(5000m).Valor),
                new ServicioDeConsolidacion(), new PoliticaDeLineaDeCorte(), Ahora).Valor;
            Ranking.LimpiarEventos();

            Lectura.UnaDelEvaluador(Evaluador.Id, Arg.Any<EvaluacionId>(), Arg.Any<CancellationToken>())
                .Returns(ci => ci.Arg<EvaluacionId>() == Adicional.Id ? Fila(Adicional) : (EvaluacionDelEvaluador?)null);
            CatalogoDeCiclos.Obtener(CicloId, Arg.Any<CancellationToken>())
                .Returns(new CicloDePostulacion(CicloId, Programa, Ahora.AddDays(-20)));
            Postulaciones.ObtenerEnEvaluacion(CicloId, Arg.Any<CancellationToken>()).Returns([
                new PostulacionEnEvaluacion(Postulacion, Postulante, CicloId, Programa, "María Rodríguez",
                    Ahora.AddDays(-10), "UCAB", "Ingeniería Informática")
            ]);
            Condiciones.ObtenerDelCiclo(
                    Programa, CicloId, Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>())
                .Returns(Result.Exito(new CondicionesDelCicloExterno(
                    2, Dinero.Crear(5000m).Valor,
                    new Dictionary<PostulacionId, Dinero> { [Postulacion] = Dinero.Crear(1000m).Valor })));
            Evaluaciones.ObtenerParaModificar(Arg.Any<EvaluacionId>(), Arg.Any<CancellationToken>())
                .Returns(ci => ci.Arg<EvaluacionId>() == Adicional.Id ? Adicional : null);
            Ciclos.ObtenerParaModificar(CicloId, Arg.Any<CancellationToken>()).Returns(_ => Ciclo);
            LecturaDeRevision.EvaluacionesDelCiclo(CicloId, Arg.Any<CancellationToken>()).Returns([
                EnRevision(Ana, 85m),
                EnRevision(Luis, 60m),
                // Lectura obsoleta: la adicional aún no está Enviada ni tiene puntaje en PostgreSQL.
                new EvaluacionEnRevision(Adicional.Id, Postulacion, Evaluador.Id, EstadoEvaluacion.EnBorrador,
                    null, Array.Empty<NotaEnRevision>())
            ]);
            Rankings.ObtenerDelCiclo(CicloId, Arg.Any<CancellationToken>()).Returns(_ => Ranking);
        }

        public ProgramaId Programa { get; } = ProgramaId.Nuevo();
        public CicloId CicloId { get; } = CicloId.Nuevo();
        public PostulacionId Postulacion { get; } = PostulacionId.Nuevo();
        public PostulanteId Postulante { get; } = PostulanteId.Nuevo();
        public UsuarioDePrueba Evaluador { get; } = new() { Rol = "MiembroDelComite" };

        public CicloDeEvaluacion Ciclo { get; }
        public Ranking Ranking { get; }
        public Evaluacion Adicional { get; }

        public CriterioId Merito => Ciclo.Rubrica.Criterios[0].Id;

        public ILecturaDeEvaluaciones Lectura { get; } = Substitute.For<ILecturaDeEvaluaciones>();
        public ICatalogoDeCiclos CatalogoDeCiclos { get; } = Substitute.For<ICatalogoDeCiclos>();
        public ICatalogoDePostulaciones Postulaciones { get; } = Substitute.For<ICatalogoDePostulaciones>();
        public ICondicionesDelPrograma Condiciones { get; } = Substitute.For<ICondicionesDelPrograma>();
        public IEvaluacionRepository Evaluaciones { get; } = Substitute.For<IEvaluacionRepository>();
        public ICicloDeEvaluacionRepository Ciclos { get; } = Substitute.For<ICicloDeEvaluacionRepository>();
        public ILecturaDeRevision LecturaDeRevision { get; } = Substitute.For<ILecturaDeRevision>();
        public IRankingRepository Rankings { get; } = Substitute.For<IRankingRepository>();

        public PosicionEnRanking Posicion => Ranking.Posiciones.Single(p => p.PostulacionId == Postulacion);

        public NotaSolicitada Nota(decimal puntuacion, string comentario) => new(Merito.Valor, puntuacion, comentario);

        public Task<Result<EvaluacionEnviadaDto>> Enviar(Evaluacion? evaluacion = null) =>
            new EnviarEvaluacionHandler(
                Evaluaciones, Ciclos, Lectura, LecturaDeRevision, Rankings,
                new PreparacionDeLaConsolidacion(CatalogoDeCiclos, Postulaciones, Condiciones),
                new ServicioDeConsolidacion(), new PoliticaDeLineaDeCorte(), Evaluador, new RelojFijo())
            .Handle(new EnviarEvaluacion((evaluacion ?? Adicional).Id.Valor, [Nota(7m, "Bien")]), default);

        public void CondicionesFalla() =>
            Condiciones.ObtenerDelCiclo(
                    Programa, CicloId, Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>())
                .Returns(RankingErrors.CondicionesNoDisponibles("Área 3 no responde"));

        public Evaluacion AdicionalVencida(DateTimeOffset LimitePropio)
        {
            var vencida = Evaluacion.Restaurar(
                Adicional.Id, CicloId, Programa, Postulacion, Evaluador.Id, EstadoEvaluacion.EnBorrador,
                Postulante, declaracion: DeclaracionDeConflicto.SinConflicto(Ahora.AddDays(-1)),
                notas: [new NotaDeCriterio(Merito, 6m, Comentario.Crear("Borrador").Valor)],
                esAdicional: true,
                fechaLimiteAdicional: FechaLimite.Crear(LimitePropio, Ahora.AddDays(-30)).Valor);
            Lectura.UnaDelEvaluador(Evaluador.Id, Arg.Any<EvaluacionId>(), Arg.Any<CancellationToken>())
                .Returns(ci => ci.Arg<EvaluacionId>() == vencida.Id ? Fila(vencida) : (EvaluacionDelEvaluador?)null);
            Evaluaciones.ObtenerParaModificar(vencida.Id, Arg.Any<CancellationToken>()).Returns(vencida);
            return vencida;
        }

        private EvaluacionDelEvaluador Fila(Evaluacion evaluacion) => new(
            evaluacion.Id, Programa, CicloId, Postulacion, evaluacion.Estado,
            evaluacion.Declaracion?.TieneConflicto, evaluacion.Declaracion?.DeclaradaEn, Ciclo.Periodo.FechaLimite?.Valor,
            Ciclo.Periodo.EstaCerrado, evaluacion.EsAdicional, evaluacion.FechaLimiteAdicional?.Valor);

        private EvaluacionEnRevision EnRevision(UsuarioId evaluador, decimal puntaje) =>
            new(EvaluacionId.Nuevo(), Postulacion, evaluador, EstadoEvaluacion.Enviada, puntaje,
                Array.Empty<NotaEnRevision>());

        private static readonly UsuarioId Ana = UsuarioId.Nuevo();
        private static readonly UsuarioId Luis = UsuarioId.Nuevo();

        private PostulacionAConsolidar Entrada(decimal p1, decimal p2) =>
            new(Postulacion, Postulante, "María Rodríguez", Ahora.AddDays(-10), Dinero.Crear(1000m).Valor,
                [Puntaje.Crear(p1).Valor, Puntaje.Crear(p2).Valor]);
    }
}

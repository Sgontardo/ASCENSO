using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rankings.CasosLimite;
using Ascenso.Evaluacion.Application.Rankings.Consolidar;
using Ascenso.Evaluacion.Application.Rankings.Consultas;
using Ascenso.Evaluacion.Application.Rankings.Emitir;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Rankings;

/// <summary>HU-20: handlers ConsolidarEvaluaciones, EmitirRanking y ObtenerRanking (CA-20.1 a CA-20.7, FA-1 a FA-6, RD-46, RD-86).</summary>
public class RankingApplicationTests
{
    private static readonly DateTimeOffset Ahora = RelojFijo.Momento;
    private static readonly DateOnly Hoy = DateOnly.FromDateTime(Ahora.UtcDateTime);

    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _cicloId = CicloId.Nuevo();
    private readonly PostulacionId _p1 = PostulacionId.Nuevo();
    private readonly PostulacionId _p2 = PostulacionId.Nuevo();
    private readonly UsuarioId _coordinador = UsuarioId.Nuevo();

    private readonly ICatalogoDeCiclos _catalogoDeCiclos = Substitute.For<ICatalogoDeCiclos>();
    private readonly ICicloDeEvaluacionRepository _ciclos = Substitute.For<ICicloDeEvaluacionRepository>();
    private readonly ICatalogoDePostulaciones _postulaciones = Substitute.For<ICatalogoDePostulaciones>();
    private readonly ICondicionesDelPrograma _condiciones = Substitute.For<ICondicionesDelPrograma>();
    private readonly ILecturaDeRevision _lecturaRevision = Substitute.For<ILecturaDeRevision>();
    private readonly IRankingRepository _rankings = Substitute.For<IRankingRepository>();
    private readonly IListaDeEsperaRepository _listas = Substitute.For<IListaDeEsperaRepository>();
    private readonly ILecturaDeRanking _lecturaRanking = Substitute.For<ILecturaDeRanking>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IComiteEvaluadorRepository _comites = Substitute.For<IComiteEvaluadorRepository>();
    private readonly ICoordinacionDeEmision _coordinacion = Substitute.For<ICoordinacionDeEmision>();

    private CicloDeEvaluacion _ciclo;
    private Ranking? _rankingGuardado;

    public RankingApplicationTests()
    {
        _coordinacion.ReservarAsync(_programa.Valor, _cicloId.Valor, Arg.Any<IReadOnlyList<Guid>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Exito());
        _usuario.Id.Returns(_coordinador);
        _usuario.Rol.Returns("Coordinador");
        _usuario.ProgramasACargo.Returns(new HashSet<ProgramaId> { _programa });
        _catalogoDeCiclos.Obtener(_cicloId, Arg.Any<CancellationToken>())
            .Returns(new CicloDePostulacion(_cicloId, _programa, Ahora.AddDays(-10)));

        _ciclo = CicloDeEvaluacion.Abrir(_cicloId, _programa, Ahora.AddDays(-10));
        _ciclo.GuardarRubrica(new DefinicionDeRubrica(
            [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, 60m), Ahora.AddDays(-5));
        var limite = FechaLimite.Crear(Ahora.AddDays(5), Ahora.AddDays(-4)).Valor;
        _ciclo.RegistrarAsignacion(limite, Ahora.AddDays(-4));
        _ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, _coordinador, Ahora.AddDays(-1));
        _ciclo.LimpiarEventos();

        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>()).Returns(_ => _ciclo);

        _postulaciones.ObtenerEnEvaluacion(_cicloId, Arg.Any<CancellationToken>()).Returns([
            new PostulacionEnEvaluacion(_p1, PostulanteId.Nuevo(), _cicloId, _programa, "María", Ahora.AddDays(-8)),
            new PostulacionEnEvaluacion(_p2, PostulanteId.Nuevo(), _cicloId, _programa, "Pedro", Ahora.AddDays(-7))
        ]);

        _condiciones.ObtenerDelCiclo(_programa, _cicloId, Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Exito(new CondicionesDelCicloExterno(
                1,
                Dinero.Crear(5000m).Valor,
                new Dictionary<PostulacionId, Dinero>
                {
                    [_p1] = Dinero.Crear(1000m).Valor,
                    [_p2] = Dinero.Crear(1000m).Valor
                })));

        _lecturaRevision.EvaluacionesDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns([
            new(EvaluacionId.Nuevo(), _p1, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 76m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p1, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 82m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p1, UsuarioId.Nuevo(), EstadoEvaluacion.Anulada, 40m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p2, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 85.5m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p2, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 85.5m, Array.Empty<NotaEnRevision>())
        ]);

        _rankings.ObtenerDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(_ => _rankingGuardado);
        _rankings.When(r => r.Agregar(Arg.Any<Ranking>())).Do(ci => _rankingGuardado = ci.Arg<Ranking>());
    }

    private ConsolidarEvaluacionesHandler ConsolidarHandler() => new(
        _ciclos, _lecturaRevision, _rankings,
        new ServicioDeConsolidacion(), new PoliticaDeLineaDeCorte(),
        new PreparacionDeLaConsolidacion(_catalogoDeCiclos, _postulaciones, _condiciones), new RelojFijo());

    private EmitirRankingHandler EmitirHandler() => new(
        _catalogoDeCiclos, _ciclos, _rankings, _listas, _usuario, new RelojFijo(), _coordinacion);

    private ObtenerRankingHandler ObtenerHandler() =>
        new(_catalogoDeCiclos, _lecturaRanking,
            new ResolutorDeDecisor(_usuario, _comites));

    [Fact]
    public async Task CA_20_1_A_CA_20_3_Consolidar_CreaPreliminarOrdenadoYAgregaAlRepositorio()
    {
        var res = await ConsolidarHandler().Handle(new ConsolidarEvaluaciones(_programa.Valor, _cicloId.Valor), default);

        res.EsExito.Should().BeTrue();
        res.Valor.Estado.Should().Be("Preliminar");
        res.Valor.Posiciones.Select(p => p.NombreDelPostulante).Should().Equal("Pedro", "María");
        res.Valor.Posiciones[1].PuntajeConsolidado.Should().Be(79.00m);
        res.Valor.LineaDeCorte.UltimaPosicionDentro.Should().Be(1);
        _rankings.Received(1).Agregar(Arg.Any<Ranking>());
    }

    [Fact]
    public async Task FA_6_ConsolidarConPreliminarExistente_RecalculaSinVolverAAgregar()
    {
        (await ConsolidarHandler().Handle(new ConsolidarEvaluaciones(_programa.Valor, _cicloId.Valor), default))
            .EsExito.Should().BeTrue();
        _rankings.ClearReceivedCalls();

        var res = await ConsolidarHandler().Handle(new ConsolidarEvaluaciones(_programa.Valor, _cicloId.Valor), default);

        res.EsExito.Should().BeTrue();
        _rankings.DidNotReceive().Agregar(Arg.Any<Ranking>());
    }

    [Fact]
    public async Task RD_07_Consolidar_ExcluyeLasEvaluacionesAnuladasDelCalculoDeDiscrepancia()
    {
        _lecturaRevision.EvaluacionesDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns([
            new(EvaluacionId.Nuevo(), _p1, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 85m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p1, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 60m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p1, UsuarioId.Nuevo(), EstadoEvaluacion.Anulada, 10m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p2, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 80m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p2, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 75m, Array.Empty<NotaEnRevision>())
        ]);

        var res = await ConsolidarHandler().Handle(new ConsolidarEvaluaciones(_programa.Valor, _cicloId.Valor), default);

        res.EsExito.Should().BeTrue();
        var maria = res.Valor.Posiciones.Single(p => p.NombreDelPostulante == "María");
        maria.Discrepancia.Should().Be(25.00m);
        res.Valor.Posiciones.Single(p => p.NombreDelPostulante == "Pedro").Discrepancia.Should().BeNull();
    }

    [Fact]
    public async Task RD_90_ConsolidarYConsultar_ExponenEnDiscrepanciaSoloConMarcaSinResolver()
    {
        _lecturaRevision.EvaluacionesDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns([
            new(EvaluacionId.Nuevo(), _p1, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 85m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p1, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 60m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p2, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 80m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p2, UsuarioId.Nuevo(), EstadoEvaluacion.Enviada, 60m, Array.Empty<NotaEnRevision>())
        ]);
        _lecturaRanking.Obtener(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => RankingDto.Desde(_rankingGuardado!));

        var consolidado = await ConsolidarHandler().Handle(
            new ConsolidarEvaluaciones(_programa.Valor, _cicloId.Valor), default);
        var consultado = await ObtenerHandler().Handle(new ObtenerRanking(_programa.Valor, _cicloId.Valor), default);

        consolidado.EsExito.Should().BeTrue();
        consultado.EsExito.Should().BeTrue();
        foreach (var dto in new[] { consolidado.Valor, consultado.Valor })
        {
            var maria = dto.Posiciones.Single(p => p.NombreDelPostulante == "María");
            maria.Discrepancia.Should().Be(25.00m);
            maria.DiscrepanciaResuelta.Should().BeFalse();
            maria.EnDiscrepancia.Should().BeTrue();

            var pedro = dto.Posiciones.Single(p => p.NombreDelPostulante == "Pedro");
            pedro.Discrepancia.Should().BeNull();
            pedro.EnDiscrepancia.Should().BeFalse();
        }
    }

    [Fact]
    public async Task RD_86_Consolidar_ConsultaArea1YArea3AntesDeBloquearElCiclo()
    {
        var orden = new List<string>();
        _postulaciones.ObtenerEnEvaluacion(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                orden.Add("area1");
                return [new PostulacionEnEvaluacion(_p1, PostulanteId.Nuevo(), _cicloId, _programa, "María", Ahora)];
            });
        _condiciones.ObtenerDelCiclo(_programa, _cicloId, Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>())
            .Returns(_ =>
            {
                orden.Add("area3");
                return Result.Exito(new CondicionesDelCicloExterno(1, Dinero.Crear(5000m).Valor,
                    new Dictionary<PostulacionId, Dinero> { [_p1] = Dinero.Crear(1000m).Valor }));
            });
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => { orden.Add("bloqueo"); return _ciclo; });

        await ConsolidarHandler().Handle(new ConsolidarEvaluaciones(_programa.Valor, _cicloId.Valor), default);

        orden.Should().Equal("area1", "area3", "bloqueo");
    }

    [Fact]
    public async Task FallaDeCondicionesDelPrograma_PropagaErrorSinBloquear()
    {
        var error = RankingErrors.CondicionesNoDisponibles("Área 3 caída");
        _condiciones.ObtenerDelCiclo(_programa, _cicloId, Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>())
            .Returns(Result.Fallo<CondicionesDelCicloExterno>(error));

        var res = await ConsolidarHandler().Handle(new ConsolidarEvaluaciones(_programa.Valor, _cicloId.Valor), default);

        res.Error.Should().Be(error);
        await _ciclos.DidNotReceiveWithAnyArgs().ObtenerParaModificar(default);
    }

    [Fact]
    public async Task Emitir_Valido_EmiteYDevuelveResumen_YRechazaVigenciaPasada()
    {
        await ConsolidarHandler().Handle(new ConsolidarEvaluaciones(_programa.Valor, _cicloId.Valor), default);

        var invalida = await EmitirHandler().Handle(new EmitirRanking(_programa.Valor, _cicloId.Valor, Hoy), default);
        invalida.Error.Should().Be(RankingErrors.VigenciaNoFutura);

        var ok = await EmitirHandler().Handle(new EmitirRanking(_programa.Valor, _cicloId.Valor, Hoy.AddDays(30)), default);
        ok.EsExito.Should().BeTrue();
        ok.Valor.Seleccionadas.Should().Be(1);
        ok.Valor.EnListaDeEspera.Should().Be(1);
    }

    [Fact]
    public async Task ObtenerRanking_SinRankingDevuelveNoEncontrado_YOtroProgramaDevuelveCicloNoEncontrado()
    {
        (await ObtenerHandler().Handle(new ObtenerRanking(_programa.Valor, _cicloId.Valor), default))
            .Error.Should().Be(RankingErrors.NoEncontrado);
        (await ObtenerHandler().Handle(new ObtenerRanking(ProgramaId.Nuevo().Valor, _cicloId.Valor), default))
            .Error.Should().Be(CicloErrors.NoEncontrado);
    }
}

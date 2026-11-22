using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Revision.Cerrar;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using FluentValidation.TestHelper;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Revision;

/// <summary>HU-19: comando CerrarPeriodoDeRevision (CA-19.1, FA-1, FA-2, RD-46, RD-71, RD-74, RD-77).</summary>
public class CerrarPeriodoDeRevisionTests
{
    private static readonly DateTimeOffset Ahora = RelojFijo.Momento;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _cicloId = CicloId.Nuevo();
    private readonly PostulacionId _p1 = PostulacionId.Nuevo();
    private readonly PostulacionId _pFuera = PostulacionId.Nuevo();
    private readonly UsuarioId _coordinador = UsuarioId.Nuevo();
    private readonly UsuarioId _ana = UsuarioId.Nuevo();
    private readonly UsuarioId _luis = UsuarioId.Nuevo();

    private readonly ICatalogoDeCiclos _catalogoDeCiclos = Substitute.For<ICatalogoDeCiclos>();
    private readonly ICicloDeEvaluacionRepository _ciclos = Substitute.For<ICicloDeEvaluacionRepository>();
    private readonly ICatalogoDePostulaciones _postulaciones = Substitute.For<ICatalogoDePostulaciones>();
    private readonly IComiteEvaluadorRepository _comites = Substitute.For<IComiteEvaluadorRepository>();
    private readonly ILecturaDeRevision _lectura = Substitute.For<ILecturaDeRevision>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();

    private CicloDeEvaluacion? _ciclo;
    private List<PostulacionEnEvaluacion> _enEvaluacion = new();
    private List<EvaluacionEnRevision> _evaluaciones = new();

    public CerrarPeriodoDeRevisionTests()
    {
        _usuario.Id.Returns(_coordinador);
        _catalogoDeCiclos.Obtener(_cicloId, Arg.Any<CancellationToken>())
            .Returns(new CicloDePostulacion(_cicloId, _programa, Ahora.AddDays(-10)));

        _ciclo = CicloDeEvaluacion.Abrir(_cicloId, _programa, Ahora.AddDays(-10));
        _ciclo.GuardarRubrica(new DefinicionDeRubrica(
            [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, null), Ahora.AddDays(-5));
        var limite = FechaLimite.Crear(Ahora.AddDays(5), Ahora.AddDays(-4)).Valor;
        _ciclo.RegistrarAsignacion(limite, Ahora.AddDays(-4));
        _ciclo.LimpiarEventos();

        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => _ciclo);

        _enEvaluacion.Add(new PostulacionEnEvaluacion(
            _p1, PostulanteId.Nuevo(), _cicloId, _programa, "María López", Ahora.AddDays(-8)));
        _postulaciones.ObtenerEnEvaluacion(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => _enEvaluacion);

        var comite = ComiteEvaluador.Conformar(_programa);
        comite.AgregarMiembro(new MiembroCandidato(_ana, "Ana Pérez", TipoDeMiembro.Interno), Ahora.AddDays(-9));
        comite.AgregarMiembro(new MiembroCandidato(_luis, "Luis Gómez", TipoDeMiembro.Externo), Ahora.AddDays(-9));
        comite.LimpiarEventos();
        _comites.ObtenerDelPrograma(_programa, Arg.Any<CancellationToken>()).Returns(comite);

        _lectura.EvaluacionesDelCiclo(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => _evaluaciones);
    }

    private CerrarPeriodoDeRevisionHandler Handler() => new(
        _catalogoDeCiclos, _ciclos, _postulaciones, _comites, _lectura, _usuario, new RelojFijo());

    private static EvaluacionEnRevision Eval(PostulacionId p, UsuarioId u, EstadoEvaluacion estado, decimal? puntaje = 80m) =>
        new(EvaluacionId.Nuevo(), p, u, estado, estado == EstadoEvaluacion.Enviada ? puntaje : null,
            Array.Empty<NotaEnRevision>());

    [Fact]
    public async Task CA_19_1_CierreValido_CierraElCicloYDevuelveCantidadDeNotificados()
    {
        _evaluaciones.AddRange([
            Eval(_p1, _ana, EstadoEvaluacion.Enviada),
            Eval(_p1, _luis, EstadoEvaluacion.Enviada)
        ]);

        var resultado = await Handler().Handle(new CerrarPeriodoDeRevision(_programa.Valor, _cicloId.Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.CicloId.Should().Be(_cicloId.Valor);
        resultado.Valor.CerradoEn.Should().Be(Ahora);
        resultado.Valor.EvaluadoresNotificados.Should().Be(2);
        _ciclo!.Periodo.EstaCerrado.Should().BeTrue();
        _ciclo.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<PeriodoDeRevisionCerrado>();
    }

    [Fact]
    public async Task FA_1_Pendientes_PropagaErrorConNombreDePostulacionYEvaluador()
    {
        _evaluaciones.AddRange([
            Eval(_p1, _ana, EstadoEvaluacion.EnBorrador),
            Eval(_p1, _luis, EstadoEvaluacion.Enviada)
        ]);

        var resultado = await Handler().Handle(new CerrarPeriodoDeRevision(_programa.Valor, _cicloId.Valor), default);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(CicloErrors.CodigoEvaluacionesPendientes);
        resultado.Error.Descripcion.Should().Contain("María López");
        resultado.Error.Descripcion.Should().Contain("Ana Pérez");
    }

    [Fact]
    public async Task FA_2_BajoMinimo_PropagaError()
    {
        _evaluaciones.AddRange([
            Eval(_p1, _ana, EstadoEvaluacion.Enviada),
            Eval(_p1, _luis, EstadoEvaluacion.Anulada)
        ]);

        var resultado = await Handler().Handle(new CerrarPeriodoDeRevision(_programa.Valor, _cicloId.Valor), default);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(CicloErrors.CodigoPostulacionesBajoMinimo);
        resultado.Error.Descripcion.Should().Contain("Requiere reasignación");
    }

    [Fact]
    public async Task RD_71_EvaluacionesDePostulacionesFueraDelCatalogo_NoImpidenElCierre()
    {
        _evaluaciones.AddRange([
            Eval(_p1, _ana, EstadoEvaluacion.Enviada),
            Eval(_p1, _luis, EstadoEvaluacion.Enviada),
            Eval(_pFuera, _ana, EstadoEvaluacion.Asignada)
        ]);

        var resultado = await Handler().Handle(new CerrarPeriodoDeRevision(_programa.Valor, _cicloId.Valor), default);

        resultado.EsExito.Should().BeTrue();
        _ciclo!.Periodo.EstaCerrado.Should().BeTrue();
    }

    [Fact]
    public async Task RD_46_CicloDeOtroPrograma_RespondeNoEncontradoSinBloquear()
    {
        var resultado = await Handler().Handle(new CerrarPeriodoDeRevision(ProgramaId.Nuevo().Valor, _cicloId.Valor), default);

        resultado.Error.Should().Be(CicloErrors.NoEncontrado);
        await _ciclos.DidNotReceiveWithAnyArgs().ObtenerParaModificar(default);
    }

    [Fact]
    public async Task SinCicloDeEvaluacion_RespondeRevisionNoIniciada()
    {
        _ciclo = null;

        var resultado = await Handler().Handle(new CerrarPeriodoDeRevision(_programa.Valor, _cicloId.Valor), default);

        resultado.Error.Should().Be(CicloErrors.RevisionNoIniciada);
    }

    [Fact]
    public async Task RD_77_CatalogoSeConsultaAntesDeTomarElBloqueoDelCiclo()
    {
        var orden = new List<string>();
        _postulaciones.ObtenerEnEvaluacion(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => { orden.Add("catalogo"); return _enEvaluacion; });
        _ciclos.ObtenerParaModificar(_cicloId, Arg.Any<CancellationToken>())
            .Returns(_ => { orden.Add("bloqueo"); return _ciclo; });
        _evaluaciones.AddRange([
            Eval(_p1, _ana, EstadoEvaluacion.Enviada),
            Eval(_p1, _luis, EstadoEvaluacion.Enviada)
        ]);

        await Handler().Handle(new CerrarPeriodoDeRevision(_programa.Valor, _cicloId.Valor), default);

        orden.Should().Equal("catalogo", "bloqueo");
    }

    [Fact]
    public void Validador_ExigeProgramaYCiclo()
    {
        var validador = new CerrarPeriodoDeRevisionValidator();
        validador.TestValidate(new CerrarPeriodoDeRevision(Guid.Empty, Guid.Empty))
            .ShouldHaveValidationErrorFor(x => x.ProgramaId);
        validador.TestValidate(new CerrarPeriodoDeRevision(Guid.Empty, Guid.Empty))
            .ShouldHaveValidationErrorFor(x => x.CicloId);
    }
}

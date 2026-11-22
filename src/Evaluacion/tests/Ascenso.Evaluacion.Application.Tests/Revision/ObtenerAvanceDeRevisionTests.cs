using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Revision.Consultas;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Visibilidad;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Revision;

/// <summary>HU-19: consulta ObtenerAvanceDeRevision (CA-19.6, FA-2, RD-73, RD-76).</summary>
public class ObtenerAvanceDeRevisionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _cicloId = CicloId.Nuevo();
    private readonly PostulacionId _p1 = PostulacionId.Nuevo();
    private readonly PostulacionId _p2 = PostulacionId.Nuevo();
    private readonly UsuarioId _ana = UsuarioId.Nuevo();
    private readonly UsuarioId _luis = UsuarioId.Nuevo();

    private readonly ICatalogoDeCiclos _catalogoDeCiclos = Substitute.For<ICatalogoDeCiclos>();
    private readonly ICicloDeEvaluacionRepository _ciclos = Substitute.For<ICicloDeEvaluacionRepository>();
    private readonly ICatalogoDePostulaciones _postulaciones = Substitute.For<ICatalogoDePostulaciones>();
    private readonly IComiteEvaluadorRepository _comites = Substitute.For<IComiteEvaluadorRepository>();
    private readonly ILecturaDeRevision _lectura = Substitute.For<ILecturaDeRevision>();

    private readonly CicloDeEvaluacion _ciclo;
    private readonly CriterioId _criterioId;
    private readonly List<PostulacionEnEvaluacion> _enEvaluacion = new();
    private readonly List<EvaluacionEnRevision> _evaluaciones = new();

    public ObtenerAvanceDeRevisionTests()
    {
        _catalogoDeCiclos.Obtener(_cicloId, Arg.Any<CancellationToken>())
            .Returns(new CicloDePostulacion(_cicloId, _programa, Ahora.AddDays(-10)));

        _ciclo = CicloDeEvaluacion.Abrir(_cicloId, _programa, Ahora.AddDays(-10));
        _ciclo.GuardarRubrica(new DefinicionDeRubrica(
            [new DefinicionDeCriterio("Mérito académico", "Desc", 100m, 0m, 10m)], 20m, null), Ahora.AddDays(-5));
        _criterioId = _ciclo.Rubrica.Criterios[0].Id;
        var limite = FechaLimite.Crear(Ahora.AddDays(5), Ahora.AddDays(-4)).Valor;
        _ciclo.RegistrarAsignacion(limite, Ahora.AddDays(-4));
        _ciclo.LimpiarEventos();

        _ciclos.Obtener(_cicloId, Arg.Any<CancellationToken>()).Returns(_ciclo);

        _enEvaluacion.Add(new PostulacionEnEvaluacion(
            _p1, PostulanteId.Nuevo(), _cicloId, _programa, "María López", Ahora.AddDays(-8)));
        _postulaciones.ObtenerEnEvaluacion(_cicloId, Arg.Any<CancellationToken>()).Returns(_ => _enEvaluacion);

        var comite = ComiteEvaluador.Conformar(_programa);
        comite.AgregarMiembro(new MiembroCandidato(_ana, "Ana Pérez", TipoDeMiembro.Interno), Ahora.AddDays(-9));
        comite.AgregarMiembro(new MiembroCandidato(_luis, "Luis Gómez", TipoDeMiembro.Externo), Ahora.AddDays(-9));
        comite.LimpiarEventos();
        _comites.ObtenerDelPrograma(_programa, Arg.Any<CancellationToken>()).Returns(comite);

        _lectura.EvaluacionesDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns(_ => _evaluaciones);
    }

    private ObtenerAvanceDeRevisionHandler Handler() => new(
        _catalogoDeCiclos, _ciclos, _postulaciones, _comites, _lectura, new PoliticaDeVisibilidad());

    [Fact]
    public async Task CA_19_6_Abierto_MuestraConteosYEvaluadoresPendientes_SinEvaluaciones()
    {
        _evaluaciones.AddRange([
            new(EvaluacionId.Nuevo(), _p1, _ana, EstadoEvaluacion.EnBorrador, null, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p1, _luis, EstadoEvaluacion.Enviada, 85m,
                [new NotaEnRevision(_criterioId, 8.5m, "Excelente")])
        ]);

        var resultado = await Handler().Handle(new ObtenerAvanceDeRevision(_programa.Valor, _cicloId.Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.RevisionCerrada.Should().BeFalse();
        resultado.Valor.Pendientes.Should().Be(1);
        resultado.Valor.PuedeCerrarse.Should().BeFalse();
        var p = resultado.Valor.Postulaciones.Should().ContainSingle().Subject;
        p.EnBorrador.Should().Be(1);
        p.Enviadas.Should().Be(1);
        p.EvaluadoresPendientes.Should().Equal("Ana Pérez");
        p.Evaluaciones.Should().BeNull();
    }

    [Fact]
    public async Task PuedeCerrarse_RequiereReasignacion_YSinEvaluaciones_CoherentesConElAgregado()
    {
        _enEvaluacion.Add(new PostulacionEnEvaluacion(
            _p2, PostulanteId.Nuevo(), _cicloId, _programa, "Sofía Ruiz", Ahora.AddDays(-8)));
        _evaluaciones.AddRange([
            new(EvaluacionId.Nuevo(), _p1, _ana, EstadoEvaluacion.Enviada, 80m, Array.Empty<NotaEnRevision>()),
            new(EvaluacionId.Nuevo(), _p1, _luis, EstadoEvaluacion.Anulada, null, Array.Empty<NotaEnRevision>())
        ]);

        var resultado = await Handler().Handle(new ObtenerAvanceDeRevision(_programa.Valor, _cicloId.Valor), default);

        resultado.Valor.PuedeCerrarse.Should().BeFalse();
        var p1 = resultado.Valor.Postulaciones.Single(x => x.PostulacionId == _p1.Valor);
        p1.RequiereReasignacion.Should().BeTrue();
        p1.SinEvaluaciones.Should().BeFalse();

        var p2 = resultado.Valor.Postulaciones.Single(x => x.PostulacionId == _p2.Valor);
        p2.RequiereReasignacion.Should().BeFalse();
        p2.SinEvaluaciones.Should().BeTrue();
    }

    [Fact]
    public async Task RD_76_Cerrado_MuestraEvaluacionesEnviadasConEvaluadorCriterioComentariosYPuntaje()
    {
        _ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora).EsExito.Should().BeTrue();
        _evaluaciones.AddRange([
            new(EvaluacionId.Nuevo(), _p1, _ana, EstadoEvaluacion.Enviada, 90m,
                [new NotaEnRevision(_criterioId, 9m, "Muy sólida")]),
            new(EvaluacionId.Nuevo(), _p1, _luis, EstadoEvaluacion.Anulada, null, Array.Empty<NotaEnRevision>())
        ]);

        var resultado = await Handler().Handle(new ObtenerAvanceDeRevision(_programa.Valor, _cicloId.Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.RevisionCerrada.Should().BeTrue();
        resultado.Valor.PuedeCerrarse.Should().BeFalse();
        var eval = resultado.Valor.Postulaciones.Single().Evaluaciones.Should().ContainSingle().Subject;
        eval.Evaluador.Should().Be("Ana Pérez");
        eval.Puntaje.Should().Be(90m);
        eval.Notas.Should().ContainSingle().Which.Should().Be(new Application.Revision.NotaConCriterioDto("Mérito académico", 9m, "Muy sólida"));
    }
}

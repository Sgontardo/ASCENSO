using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.MisEvaluaciones.Consultas;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Visibilidad;
using NSubstitute;
using EvaluacionDomain = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

namespace Ascenso.Evaluacion.Application.Tests.Revision;

/// <summary>HU-19: consulta ObtenerPuntuacionesDelComite (CA-19.3, CA-19.4, RD-56, RD-75).</summary>
public class ObtenerPuntuacionesDelComiteTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly CicloId _cicloId = CicloId.Nuevo();
    private readonly PostulacionId _p1 = PostulacionId.Nuevo();
    private readonly UsuarioId _ana = UsuarioId.Nuevo();
    private readonly UsuarioId _luis = UsuarioId.Nuevo();
    private readonly UsuarioId _carla = UsuarioId.Nuevo();

    private readonly IEvaluacionRepository _evaluaciones = Substitute.For<IEvaluacionRepository>();
    private readonly ICicloDeEvaluacionRepository _ciclos = Substitute.For<ICicloDeEvaluacionRepository>();
    private readonly ILecturaDeRevision _lectura = Substitute.For<ILecturaDeRevision>();
    private readonly IComiteEvaluadorRepository _comites = Substitute.For<IComiteEvaluadorRepository>();
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();

    private readonly CicloDeEvaluacion _ciclo;
    private readonly CriterioId _criterioId;

    public ObtenerPuntuacionesDelComiteTests()
    {
        _usuario.Id.Returns(_ana);

        _ciclo = CicloDeEvaluacion.Abrir(_cicloId, _programa, Ahora.AddDays(-10));
        _ciclo.GuardarRubrica(new DefinicionDeRubrica(
            [new DefinicionDeCriterio("Mérito", "Desc", 100m, 0m, 10m)], 20m, null), Ahora.AddDays(-5));
        _criterioId = _ciclo.Rubrica.Criterios[0].Id;
        var limite = FechaLimite.Crear(Ahora.AddDays(5), Ahora.AddDays(-4)).Valor;
        _ciclo.RegistrarAsignacion(limite, Ahora.AddDays(-4));
        _ciclo.LimpiarEventos();

        _ciclos.Obtener(_cicloId, Arg.Any<CancellationToken>()).Returns(_ciclo);

        var comite = ComiteEvaluador.Conformar(_programa);
        comite.AgregarMiembro(new MiembroCandidato(_ana, "Ana Pérez", TipoDeMiembro.Interno), Ahora.AddDays(-9));
        comite.AgregarMiembro(new MiembroCandidato(_luis, "Luis Gómez", TipoDeMiembro.Externo), Ahora.AddDays(-9));
        comite.AgregarMiembro(new MiembroCandidato(_carla, "Carla Ruiz", TipoDeMiembro.Interno), Ahora.AddDays(-9));
        comite.LimpiarEventos();
        _comites.ObtenerDelPrograma(_programa, Arg.Any<CancellationToken>()).Returns(comite);
    }

    private ObtenerPuntuacionesDelComiteHandler Handler() => new(
        _evaluaciones, _ciclos, _lectura, _comites, _usuario, new PoliticaDeVisibilidad());

    private EvaluacionDomain EvalPropia(EvaluacionId id, UsuarioId dueno, EstadoEvaluacion estado) =>
        EvaluacionDomain.Restaurar(id, _cicloId, _programa, _p1, dueno, estado);

    [Fact]
    public async Task CA_19_3_Cerrado_DevuelveSoloEnviadasConNombreYEsPropia_ExcluyendoAnuladas()
    {
        _ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora).EsExito.Should().BeTrue();
        var propiaId = EvaluacionId.Nuevo();
        _evaluaciones.ObtenerPorId(propiaId, Arg.Any<CancellationToken>())
            .Returns(EvalPropia(propiaId, _ana, EstadoEvaluacion.Enviada));
        _lectura.EvaluacionesDelCiclo(_cicloId, Arg.Any<CancellationToken>()).Returns([
            new(propiaId, _p1, _ana, EstadoEvaluacion.Enviada, 85m, [new(_criterioId, 8.5m, "Buena")]),
            new(EvaluacionId.Nuevo(), _p1, _luis, EstadoEvaluacion.Enviada, 90m, [new(_criterioId, 9m, "Excelente")]),
            new(EvaluacionId.Nuevo(), _p1, _carla, EstadoEvaluacion.Anulada, null, Array.Empty<NotaEnRevision>())
        ]);

        var resultado = await Handler().Handle(new ObtenerPuntuacionesDelComite(propiaId.Valor), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Evaluaciones.Should().HaveCount(2);
        resultado.Valor.Evaluaciones.Should().ContainSingle(e => e.Evaluador == "Ana Pérez" && e.EsPropia && e.Puntaje == 85m);
        resultado.Valor.Evaluaciones.Should().ContainSingle(e => e.Evaluador == "Luis Gómez" && !e.EsPropia && e.Puntaje == 90m);
        resultado.Valor.Evaluaciones.Should().NotContain(e => e.Evaluador == "Carla Ruiz");
    }

    [Fact]
    public async Task PeriodoAbierto_RechazaConRevisionAbierta()
    {
        var propiaId = EvaluacionId.Nuevo();
        _evaluaciones.ObtenerPorId(propiaId, Arg.Any<CancellationToken>())
            .Returns(EvalPropia(propiaId, _ana, EstadoEvaluacion.Enviada));

        var resultado = await Handler().Handle(new ObtenerPuntuacionesDelComite(propiaId.Valor), default);

        resultado.Error.Should().Be(EvaluacionErrors.RevisionAbierta);
    }

    [Fact]
    public async Task PropiaAnulada_RechazaConPuntuacionesAccesoDenegado()
    {
        _ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora).EsExito.Should().BeTrue();
        var propiaId = EvaluacionId.Nuevo();
        _evaluaciones.ObtenerPorId(propiaId, Arg.Any<CancellationToken>())
            .Returns(EvalPropia(propiaId, _ana, EstadoEvaluacion.Anulada));

        var resultado = await Handler().Handle(new ObtenerPuntuacionesDelComite(propiaId.Valor), default);

        resultado.Error.Should().Be(EvaluacionErrors.PuntuacionesAccesoDenegado);
    }

    [Fact]
    public async Task CA_19_4_RD_56_EvaluacionAjena_RespondeNoEncontrado()
    {
        _ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora).EsExito.Should().BeTrue();
        var ajenaId = EvaluacionId.Nuevo();
        _evaluaciones.ObtenerPorId(ajenaId, Arg.Any<CancellationToken>())
            .Returns(EvalPropia(ajenaId, _luis, EstadoEvaluacion.Enviada));

        var resultado = await Handler().Handle(new ObtenerPuntuacionesDelComite(ajenaId.Valor), default);

        resultado.Error.Should().Be(EvaluacionErrors.NoEncontrado);
    }
}

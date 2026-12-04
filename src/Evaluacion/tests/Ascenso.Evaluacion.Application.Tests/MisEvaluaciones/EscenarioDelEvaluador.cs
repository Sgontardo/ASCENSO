using Ascenso.Evaluacion.Application.Abstracciones;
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
/// Puertos sustitutos de las HU-17 y HU-18: el evaluador actual con una evaluación Asignada de una postulación En
/// evaluación, en un ciclo con la revisión abierta y una rúbrica de un criterio (Mérito, peso 100, rango 0–10).
/// </summary>
internal sealed class EscenarioDelEvaluador
{
    public static readonly DateTimeOffset Ahora = RelojFijo.Momento;
    public static readonly DateTimeOffset Limite = Ahora.AddDays(15);

    public EscenarioDelEvaluador()
    {
        Ciclo = CicloDeEvaluacion.Abrir(CicloId, Programa, Ahora.AddDays(-20));
        Ciclo.GuardarRubrica(new DefinicionDeRubrica(
            new[] { new DefinicionDeCriterio("Mérito", "Promedio", 100m, 0m, 10m) }, 20m, null), Ahora);
        Ciclo.RegistrarAsignacion(FechaLimite.Crear(Limite, Ahora).Valor, Ahora);
        Ciclo.LimpiarEventos();

        Evaluacion = Nueva(Evaluador.Id, EstadoEvaluacion.Asignada);

        Evaluaciones.ObtenerPorId(Arg.Any<EvaluacionId>(), Arg.Any<CancellationToken>())
            .Returns(c => Todas.FirstOrDefault(e => e.Id == c.Arg<EvaluacionId>()));
        Evaluaciones.ObtenerParaModificar(Arg.Any<EvaluacionId>(), Arg.Any<CancellationToken>())
            .Returns(c => Todas.FirstOrDefault(e => e.Id == c.Arg<EvaluacionId>()));
        Ciclos.Obtener(CicloId, Arg.Any<CancellationToken>()).Returns(_ => Ciclo);
        Ciclos.ObtenerConPeriodoBloqueado(CicloId, Arg.Any<CancellationToken>()).Returns(_ => Ciclo);
        Postulaciones.ObtenerEnEvaluacion(CicloId, Arg.Any<CancellationToken>()).Returns(new[]
        {
            new PostulacionEnEvaluacion(Postulacion, Postulante, CicloId, Programa, "María Rodríguez",
                Ahora.AddDays(-10), "UCAB", "Ingeniería Informática")
        });
        CatalogoDeCiclos.Obtener(CicloId, Arg.Any<CancellationToken>())
            .Returns(new CicloDePostulacion(CicloId, Programa, Ahora.AddDays(-20)));
        Rankings.ObtenerDelCiclo(CicloId, Arg.Any<CancellationToken>()).Returns((Domain.Rankings.Ranking?)null);
    }

    public ProgramaId Programa { get; } = ProgramaId.Nuevo();
    public CicloId CicloId { get; } = CicloId.Nuevo();
    public PostulacionId Postulacion { get; } = PostulacionId.Nuevo();
    public PostulanteId Postulante { get; } = PostulanteId.Nuevo();
    public UsuarioDePrueba Evaluador { get; } = new() { Rol = "MiembroDelComite" };

    public CicloDeEvaluacion Ciclo { get; }
    public Evaluacion Evaluacion { get; }
    public List<Evaluacion> Todas { get; } = new();

    public IEvaluacionRepository Evaluaciones { get; } = Substitute.For<IEvaluacionRepository>();
    public ICicloDeEvaluacionRepository Ciclos { get; } = Substitute.For<ICicloDeEvaluacionRepository>();
    public ICatalogoDePostulaciones Postulaciones { get; } = Substitute.For<ICatalogoDePostulaciones>();
    public ILecturaDeEvaluaciones Lectura { get; } = Substitute.For<ILecturaDeEvaluaciones>();
    public ILecturaDeRubricas Rubricas { get; } = Substitute.For<ILecturaDeRubricas>();
    public IConsultaDeExpediente Expedientes { get; } = Substitute.For<IConsultaDeExpediente>();
    public ICatalogoDeCiclos CatalogoDeCiclos { get; } = Substitute.For<ICatalogoDeCiclos>();
    public ICondicionesDelPrograma Condiciones { get; } = Substitute.For<ICondicionesDelPrograma>();
    public ILecturaDeRevision LecturaDeRevision { get; } = Substitute.For<ILecturaDeRevision>();
    public IRankingRepository Rankings { get; } = Substitute.For<IRankingRepository>();

    /// <summary>Una evaluación de la postulación del escenario, del evaluador indicado.</summary>
    public Evaluacion Nueva(UsuarioId evaluador, EstadoEvaluacion estado, MotivoDeAnulacion? motivo = null,
        DeclaracionDeConflicto? declaracion = null, IReadOnlyCollection<NotaDeCriterio>? notas = null)
    {
        var evaluacion = Evaluacion.Restaurar(EvaluacionId.Nuevo(), CicloId, Programa, Postulacion, evaluador, estado,
            Postulante, motivo, declaracion, notas);
        Todas.Add(evaluacion);
        return evaluacion;
    }

    /// <summary>El único criterio de la rúbrica del escenario.</summary>
    public CriterioId Merito => Ciclo.Rubrica.Criterios[0].Id;

    /// <summary>Una evaluación del evaluador actual con la declaración sin conflicto registrada (HU-18).</summary>
    public Evaluacion Declarada(EstadoEvaluacion estado = EstadoEvaluacion.Asignada) =>
        Nueva(Evaluador.Id, estado, declaracion: DeclaracionDeConflicto.SinConflicto(Ahora.AddDays(-1)));

    /// <summary>Fila de lectura de una evaluación del escenario.</summary>
    public EvaluacionDelEvaluador Fila(Evaluacion evaluacion, bool revisionCerrada = false) => new(
        evaluacion.Id, evaluacion.ProgramaId, evaluacion.CicloId, evaluacion.PostulacionId, evaluacion.Estado,
        evaluacion.Declaracion?.TieneConflicto, evaluacion.Declaracion?.DeclaradaEn, Limite, revisionCerrada);
}

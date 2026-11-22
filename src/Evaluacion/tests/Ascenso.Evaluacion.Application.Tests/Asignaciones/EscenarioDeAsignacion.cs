using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.Tests.Apoyo;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using NSubstitute;

namespace Ascenso.Evaluacion.Application.Tests.Asignaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>
/// Puertos sustitutos de la HU-16: un ciclo del programa con rúbrica Vigente, un comité con Ana, Luis y Marta
/// activos, y dos postulaciones En evaluación sin evaluaciones.
/// </summary>
internal sealed class EscenarioDeAsignacion
{
    public static readonly DateTimeOffset Ahora = RelojFijo.Momento;
    public static readonly DateTimeOffset Apertura = new(2026, 11, 1, 8, 0, 0, TimeSpan.Zero);
    public static readonly DateTimeOffset Limite = Ahora.AddDays(15);

    public EscenarioDeAsignacion()
    {
        Ciclo = CicloDeEvaluacion.Abrir(CicloId, Programa, Apertura);
        Ciclo.GuardarRubrica(new DefinicionDeRubrica(
            new[] { new DefinicionDeCriterio("Mérito", "Promedio", 100m, 0m, 10m) }, 20m, null), Ahora);
        Ciclo.LimpiarEventos();

        Comite = ComiteEvaluador.Conformar(Programa);
        foreach (var miembro in new[] { Ana, Luis, Marta })
            Comite.AgregarMiembro(miembro, Ahora);
        Comite.LimpiarEventos();

        CatalogoDeCiclos.Obtener(CicloId, Arg.Any<CancellationToken>())
            .Returns(new CicloDePostulacion(CicloId, Programa, Apertura));
        Ciclos.Obtener(CicloId, Arg.Any<CancellationToken>()).Returns(_ => Ciclo);
        Ciclos.ObtenerParaModificar(CicloId, Arg.Any<CancellationToken>()).Returns(_ => Ciclo);
        Postulaciones.ObtenerEnEvaluacion(CicloId, Arg.Any<CancellationToken>()).Returns(new[]
        {
            new PostulacionEnEvaluacion(P1, Postulante1, CicloId, Programa, "María Rodríguez", Apertura.AddDays(1)),
            new PostulacionEnEvaluacion(P2, Postulante2, CicloId, Programa, "José Silva", Apertura.AddDays(2))
        });
        Comites.ObtenerDelPrograma(Programa, Arg.Any<CancellationToken>()).Returns(_ => Comite);
        Evaluaciones.ObtenerDeLasPostulaciones(Arg.Any<IReadOnlyCollection<PostulacionId>>(), Arg.Any<CancellationToken>())
            .Returns(_ => Existentes);
        Evaluaciones.MiembrosConConflictoCon(Arg.Any<PostulanteId>(), CicloId, Arg.Any<CancellationToken>())
            .Returns(new HashSet<UsuarioId>());
        Evaluaciones.Agregar(Arg.Do<Evaluacion>(Agregadas.Add));
    }

    public ProgramaId Programa { get; } = ProgramaId.Nuevo();
    public CicloId CicloId { get; } = CicloId.Nuevo();
    public PostulacionId P1 { get; } = PostulacionId.Nuevo();
    public PostulacionId P2 { get; } = PostulacionId.Nuevo();
    public PostulanteId Postulante1 { get; } = PostulanteId.Nuevo();
    public PostulanteId Postulante2 { get; } = PostulanteId.Nuevo();

    public MiembroCandidato Ana { get; } = new(UsuarioId.Nuevo(), "Ana Pérez", TipoDeMiembro.Interno);
    public MiembroCandidato Luis { get; } = new(UsuarioId.Nuevo(), "Luis Gómez", TipoDeMiembro.Externo);
    public MiembroCandidato Marta { get; } = new(UsuarioId.Nuevo(), "Marta Ruiz", TipoDeMiembro.Interno);

    public CicloDeEvaluacion? Ciclo { get; set; }
    public ComiteEvaluador? Comite { get; set; }
    public List<Evaluacion> Existentes { get; } = new();
    public List<Evaluacion> Agregadas { get; } = new();

    public ICatalogoDeCiclos CatalogoDeCiclos { get; } = Substitute.For<ICatalogoDeCiclos>();
    public ICicloDeEvaluacionRepository Ciclos { get; } = Substitute.For<ICicloDeEvaluacionRepository>();
    public ICatalogoDePostulaciones Postulaciones { get; } = Substitute.For<ICatalogoDePostulaciones>();
    public IComiteEvaluadorRepository Comites { get; } = Substitute.For<IComiteEvaluadorRepository>();
    public IEvaluacionRepository Evaluaciones { get; } = Substitute.For<IEvaluacionRepository>();
    public ILecturaDeAsignaciones Lectura { get; } = Substitute.For<ILecturaDeAsignaciones>();
    public UsuarioDePrueba Coordinador { get; } = new();

    /// <summary>Abre la revisión del ciclo como si ya hubiera habido una asignación.</summary>
    public void ConPrimeraAsignacionHecha()
    {
        Ciclo!.RegistrarAsignacion(FechaLimite.Crear(Limite, Ahora).Valor, Ahora);
        Ciclo.LimpiarEventos();
    }

    /// <summary>Evaluación ya existente de una postulación.</summary>
    public Evaluacion Existente(PostulacionId postulacion, PostulanteId postulante, MiembroCandidato evaluador,
        EstadoEvaluacion estado, MotivoDeAnulacion? motivo = null)
    {
        var evaluacion = Evaluacion.Restaurar(EvaluacionId.Nuevo(), CicloId, Programa, postulacion,
            evaluador.UsuarioId, estado, postulante, motivo);
        Existentes.Add(evaluacion);
        return evaluacion;
    }
}

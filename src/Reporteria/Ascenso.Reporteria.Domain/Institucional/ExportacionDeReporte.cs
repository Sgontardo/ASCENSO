using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Domain.Institucional;

// Consolidado institucional (HU-69; docs/ddd/area-6/10-agregado-reporte-de-impacto.md §3 y §4.1).

public enum Agrupacion
{
    Ninguna,
    Periodo,
    Programa,
    Universidad,
    Carrera
}

public enum FormatoDeReporte
{
    Csv,
    Pdf
}

public enum EstadoDeExportacionDeReporte
{
    EnProceso,
    Lista,
    Fallida
}

/// <summary>
/// Filtros de la vista: un periodo (código AAAA-N) o todos (<see cref="TodosLosPeriodos"/>), y opcionalmente programa,
/// universidad y carrera; más la agrupación. Lo que la persona eligió se conserva tal cual (FA-2).
/// </summary>
public sealed record FiltrosInstitucionales(
    string Periodo, Guid? ProgramaId, Guid? UniversidadId, Guid? CarreraId, Agrupacion Agrupar)
{
    public const string TodosLosPeriodos = "todos";

    public bool TodosLosPeriodosElegidos => string.Equals(Periodo, TodosLosPeriodos, StringComparison.OrdinalIgnoreCase);

    /// <summary>Todos los periodos de todos los programas: la exportación va en segundo plano (FA-1).</summary>
    public bool EsConsultaGrande => TodosLosPeriodosElegidos && ProgramaId is null;

    public static Result<FiltrosInstitucionales> Crear(string periodo, Guid? programa, Guid? universidad, Guid? carrera, Agrupacion agrupar)
    {
        if (string.IsNullOrWhiteSpace(periodo)) return InstitucionalErrors.FiltrosInvalidos;
        if (programa == Guid.Empty || universidad == Guid.Empty || carrera == Guid.Empty) return InstitucionalErrors.FiltrosInvalidos;
        if (!Enum.IsDefined(agrupar)) return InstitucionalErrors.FiltrosInvalidos;
        return new FiltrosInstitucionales(periodo.Trim(), programa, universidad, carrera, agrupar);
    }
}

/// <summary>Exportación del consolidado (FA-1): en la misma petición o en segundo plano si es grande.</summary>
public sealed class ExportacionDeReporte : RaizDeAgregado
{
    private ExportacionDeReporte() { }

    public Guid Id { get; private set; }
    public UsuarioId SolicitanteId { get; private set; }
    public string Periodo { get; private set; } = string.Empty;
    public Guid? ProgramaId { get; private set; }
    public Guid? UniversidadId { get; private set; }
    public Guid? CarreraId { get; private set; }
    public Agrupacion Agrupar { get; private set; }
    public FormatoDeReporte Formato { get; private set; }
    public EstadoDeExportacionDeReporte Estado { get; private set; }
    public bool EnSegundoPlano { get; private set; }
    public DateTimeOffset SolicitadaEn { get; private set; }
    public DateTimeOffset? TerminadaEn { get; private set; }
    public string? Motivo { get; private set; }

    public FiltrosInstitucionales Filtros => new(Periodo, ProgramaId, UniversidadId, CarreraId, Agrupar);

    public string NombreDelArchivo =>
        $"consolidado-institucional-{(Filtros.TodosLosPeriodosElegidos ? "todos" : Periodo)}-{Id.ToString()[..8]}.{Formato.ToString().ToLowerInvariant()}";

    public static ExportacionDeReporte Solicitar(FiltrosInstitucionales filtros, FormatoDeReporte formato, UsuarioId solicitante,
        bool enSegundoPlano, DateTimeOffset ahora) => new()
    {
        Id = Guid.NewGuid(),
        SolicitanteId = solicitante,
        Periodo = filtros.Periodo,
        ProgramaId = filtros.ProgramaId,
        UniversidadId = filtros.UniversidadId,
        CarreraId = filtros.CarreraId,
        Agrupar = filtros.Agrupar,
        Formato = formato,
        Estado = EstadoDeExportacionDeReporte.EnProceso,
        EnSegundoPlano = enSegundoPlano,
        SolicitadaEn = ahora
    };

    /// <summary>Archivo listo: queda en la bitácora con usuario, filtros y formato (RN-03).</summary>
    public Result Completar(DateTimeOffset ahora)
    {
        if (Estado != EstadoDeExportacionDeReporte.EnProceso) return InstitucionalErrors.YaTerminada;
        Estado = EstadoDeExportacionDeReporte.Lista;
        TerminadaEn = ahora;
        Registrar(new ReporteInstitucionalExportado(Id, SolicitanteId.Valor, Periodo, ProgramaId, UniversidadId, CarreraId,
            Agrupar.ToString(), Formato.ToString(), EnSegundoPlano, ahora));
        return Result.Exito();
    }

    public Result Fallar(string motivo, DateTimeOffset ahora)
    {
        if (Estado != EstadoDeExportacionDeReporte.EnProceso) return InstitucionalErrors.YaTerminada;
        Estado = EstadoDeExportacionDeReporte.Fallida;
        TerminadaEn = ahora;
        Motivo = motivo;
        Registrar(new ExportacionDeReporteFallida(Id, SolicitanteId.Valor, motivo, ahora));
        return Result.Exito();
    }
}

public static class InstitucionalErrors
{
    public static readonly Error FiltrosInvalidos = new("Validacion.FiltrosInstitucionales",
        "Revise los filtros: periodo (AAAA-N o \"todos\"), programa, universidad, carrera y agrupación.");
    public static readonly Error FormatoInvalido = new("Validacion.FormatoDeReporte", "El formato debe ser csv o pdf.");
    public static readonly Error NoEncontrada = new("Institucional.ExportacionNoEncontrado", "La exportación no existe.");
    public static readonly Error NoLista = new("Institucional.ExportacionNoLista", "La exportación todavía no está lista.");
    public static readonly Error YaTerminada = new("Institucional.ExportacionTerminada", "La exportación ya terminó.");
}

/// <summary>Cada exportación del consolidado (no la consulta), con sus filtros. Comunicaciones avisa si fue en segundo plano.</summary>
public sealed record ReporteInstitucionalExportado(
    Guid ExportacionDeReporteId, Guid SolicitanteId, string Periodo, Guid? ProgramaId, Guid? UniversidadId, Guid? CarreraId,
    string Agrupar, string Formato, bool EnSegundoPlano, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record ExportacionDeReporteFallida(Guid ExportacionDeReporteId, Guid SolicitanteId, string Motivo, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

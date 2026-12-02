using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Domain.Ciclos;

public enum EstadoCiclo
{
    Programado = 1,
    Abierto = 2,
    Cerrado = 3
}

public sealed record CicloDePostulacionPublicado(Guid EventoId, Guid CicloId, Guid ProgramaId, DateTimeOffset OcurridoEn) : IEventoDeDominio;
public sealed record CicloDePostulacionModificado(Guid EventoId, Guid CicloId, DateTimeOffset OcurridoEn) : IEventoDeDominio;
public sealed record CicloDePostulacionAbierto(Guid EventoId, Guid CicloId, DateTimeOffset OcurridoEn) : IEventoDeDominio;
public sealed record CicloDePostulacionCerrado(Guid EventoId, Guid CicloId, Guid ProgramaId, DateTimeOffset OcurridoEn) : IEventoDeDominio;
public sealed record TotalesDeCierre(int TotalEnVerificacion, int TotalSinEfecto, int TotalRetiradas, int TotalRecibidas)
{
    public bool SinEnvios => TotalRecibidas == 0;
}
public sealed record ResumenDeCicloProcesado(Guid EventoId, Guid CicloId, Guid ProgramaId,
    Guid CoordinadorId, TotalesDeCierre Totales, DateTimeOffset OcurridoEn) : IEventoDeDominio;

public sealed class CicloPostulacion : RaizDeAgregado<Guid>
{
    public Guid ProgramaId { get; private set; }
    public Guid PeriodoAcademicoId { get; private set; }
    public string PeriodoAcademico { get; private set; } = string.Empty;
    public VentanaCiclo Ventana { get; private set; } = default!;
    public Cupo Cupo { get; private set; } = default!;
    public CriteriosAdicionales Criterios { get; private set; } = default!;
    public IReadOnlyList<DocumentoRequerido> Documentos { get; private set; } = Array.Empty<DocumentoRequerido>();
    public ElegibilidadHeredada Elegibilidad { get; private set; } = default!;
    public EstadoCiclo Estado { get; private set; }
    public bool CierreProcesado { get; private set; }
    public TotalesDeCierre? TotalesCierre { get; private set; }

    private CicloPostulacion() { }

    public static Result<CicloPostulacion> Publicar(
        Guid programaId,
        string estadoPrograma,
        string periodoAcademico,
        VentanaCiclo ventana,
        Cupo cupo,
        CriteriosAdicionales criterios,
        IReadOnlyList<DocumentoRequerido> documentos,
        ElegibilidadHeredada elegibilidad,
        DateTimeOffset ahora,
        bool aperturaInmediata = false,
        Guid periodoAcademicoId = default)
    {
        if (!string.Equals(estadoPrograma, "Vigente", StringComparison.OrdinalIgnoreCase))
            return Error.ReglaDeNegocio("Ciclo.ProgramaNoVigente",
                $"El programa está en estado {estadoPrograma}. La Dirección debe aprobarlo antes de publicar un ciclo.");

        var validacionDocs = ValidarDocumentos(documentos);
        if (validacionDocs.EsFallido)
            return Result.Fallo<CicloPostulacion>(validacionDocs.Error);

        var ciclo = new CicloPostulacion
        {
            Id = Guid.NewGuid(),
            ProgramaId = programaId,
            PeriodoAcademicoId = periodoAcademicoId,
            PeriodoAcademico = periodoAcademico,
            Ventana = ventana,
            Cupo = cupo,
            Criterios = criterios,
            Documentos = documentos.ToArray(),
            Elegibilidad = elegibilidad,
            Estado = aperturaInmediata ? EstadoCiclo.Abierto : EstadoCiclo.Programado
        };

        ciclo.AgregarEvento(new CicloDePostulacionPublicado(Guid.NewGuid(), ciclo.Id, programaId, ahora));
        if (aperturaInmediata)
            ciclo.AgregarEvento(new CicloDePostulacionAbierto(Guid.NewGuid(), ciclo.Id, ahora));

        return ciclo;
    }

    public Result Modificar(
        VentanaCiclo ventana,
        Cupo cupo,
        CriteriosAdicionales criterios,
        IReadOnlyList<DocumentoRequerido> documentos,
        DateTimeOffset ahora,
        Guid? periodoAcademicoId = null,
        string? periodoAcademico = null,
        bool aperturaInmediata = false)
    {
        if (!PuedeEditar(ahora))
            return Result.Fallo(ErrorReglaNoEditable);

        var validacionDocs = ValidarDocumentos(documentos);
        if (validacionDocs.EsFallido)
            return validacionDocs;

        Ventana = ventana;
        Cupo = cupo;
        Criterios = criterios;
        Documentos = documentos.ToArray();
        PeriodoAcademicoId = periodoAcademicoId ?? PeriodoAcademicoId;
        PeriodoAcademico = periodoAcademico ?? PeriodoAcademico;

        AgregarEvento(new CicloDePostulacionModificado(Guid.NewGuid(), Id, ahora));
        if (aperturaInmediata)
            Abrir(ahora);
        return Result.Exito();
    }

    public void Abrir(DateTimeOffset ahora)
    {
        if (Estado != EstadoCiclo.Programado || ahora < Ventana.Apertura)
            return;

        Estado = EstadoCiclo.Abierto;
        AgregarEvento(new CicloDePostulacionAbierto(Guid.NewGuid(), Id, ahora));
    }

    public void Cerrar(DateTimeOffset ahora)
    {
        if (Estado != EstadoCiclo.Abierto || ahora < Ventana.Cierre)
            return;

        Estado = EstadoCiclo.Cerrado;
        AgregarEvento(new CicloDePostulacionCerrado(Guid.NewGuid(), Id, ProgramaId, ahora));
    }

    public bool AdmiteEnvio(DateTimeOffset ahora) => Ventana.AdmiteEnvio(ahora);

    public bool MarcarCierreProcesado(Guid coordinadorId, TotalesDeCierre totales, DateTimeOffset ahora)
    {
        if (Estado != EstadoCiclo.Cerrado || CierreProcesado || coordinadorId == Guid.Empty) return false;
        CierreProcesado = true;
        TotalesCierre = totales;
        AgregarEvento(new ResumenDeCicloProcesado(Guid.NewGuid(), Id, ProgramaId, coordinadorId, totales, ahora));
        return true;
    }

    public bool PuedeEditar(DateTimeOffset ahora) => Estado == EstadoCiclo.Programado && ahora < Ventana.Apertura;

    public static readonly Error ErrorReglaNoEditable = Error.ReglaDeNegocio(
        "Ciclo.NoEditable", "Solo se puede editar un ciclo Programado antes de su apertura. Las ventanas abiertas no se extienden.");

    internal static CicloPostulacion Restaurar(Guid id, Guid programaId, Guid periodoId, string codigo,
        DateTimeOffset apertura, DateTimeOffset cierre, DateTimeOffset limite, int cupo, decimal? promedio,
        decimal? ingreso, IReadOnlyList<DocumentoRequerido> documentos, ElegibilidadHeredada elegibilidad, EstadoCiclo estado,
        bool cierreProcesado = false, TotalesDeCierre? totalesCierre = null) =>
        new()
        {
            Id = id, ProgramaId = programaId, PeriodoAcademicoId = periodoId, PeriodoAcademico = codigo,
            Ventana = VentanaCiclo.Restaurar(apertura, cierre, limite), Cupo = Cupo.Crear(cupo, cupo).Valor,
            Criterios = CriteriosAdicionales.Crear(promedio, ingreso).Valor, Documentos = documentos,
            Elegibilidad = elegibilidad, Estado = estado, CierreProcesado = cierreProcesado, TotalesCierre = totalesCierre
        };

    private static Result ValidarDocumentos(IReadOnlyList<DocumentoRequerido> documentos)
    {
        if (documentos.Count == 0 || !documentos.Any(d => d?.Obligatorio == true))
            return Result.Fallo(Error.Validacion("Ciclo.SinDocumentoObligatorio", "Debe haber al menos un documento obligatorio."));

        if (documentos.Any(d => d is null || string.IsNullOrWhiteSpace(d.TipoDocumento)))
            return Result.Fallo(Error.Validacion("Ciclo.DocumentoInvalido", "Indique el tipo de cada documento."));

        var repetido = documentos
            .GroupBy(d => EsConstanciaAcademica(d.TipoDocumento)
                ? "ConstanciaAcademica" : d.TipoDocumento.Trim(), StringComparer.OrdinalIgnoreCase)
            .FirstOrDefault(g => g.Count() > 1);

        if (repetido is not null)
            return Result.Fallo(Error.Validacion("Ciclo.TipoDocumentoRepetido", $"El tipo de documento {repetido.Key} está repetido."));

        if (!documentos.Any(d => d.Obligatorio && EsConstanciaAcademica(d.TipoDocumento)))
            return Result.Fallo(Error.Validacion("Ciclo.ConstanciaAcademicaRequerida",
                "La constancia de inscripción o admisión debe ser obligatoria."));

        return Result.Exito();
    }

    private static readonly HashSet<string> NombresDeConstancia = new(StringComparer.OrdinalIgnoreCase)
    {
        "ConstanciaAcademica", "Constancia de inscripción o admisión",
        "Constancia de inscripción", "Constancia de admisión"
    };

    private static bool EsConstanciaAcademica(string tipo) => NombresDeConstancia.Contains(tipo.Trim());
}

public static class PoliticaVentanaSinSuperposicion
{
    public static Result Validar(VentanaCiclo nueva, IEnumerable<(Guid CicloId, VentanaCiclo Ventana)> existentes)
    {
        foreach (var (cicloId, ventana) in existentes)
        {
            if (nueva.SeSuperponeCon(ventana))
                return Result.Fallo(Error.ReglaDeNegocio("Ciclo.VentanaSuperpuesta", $"La ventana se superpone con el ciclo existente {cicloId}."));
        }

        return Result.Exito();
    }
}

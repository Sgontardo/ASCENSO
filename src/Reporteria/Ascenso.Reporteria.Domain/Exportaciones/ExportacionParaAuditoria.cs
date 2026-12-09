using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Domain.Exportaciones;

// Exportación para auditoría externa (HU-72; docs/ddd/area-6/12-agregado-exportacion-para-auditoria.md).

public enum EstadoDeExportacion
{
    Solicitada,
    Generada,
    SinDatos,
    Fallida
}

/// <summary>
/// Programa (uno o todos) y periodo académico o rango de fechas: exactamente uno de los dos. El periodo se traduce a
/// sus fechas con el calendario del Área 7 antes de crear la exportación, así el paquete no cambia si el calendario
/// se corrige después.
/// </summary>
public sealed record FiltrosDeAuditoria(Guid? ProgramaId, string? Periodo, DateOnly Desde, DateOnly Hasta)
{
    public const int DiasMaximos = 3660;

    public static Result<FiltrosDeAuditoria> PorRango(Guid? programaId, DateOnly desde, DateOnly hasta) =>
        Crear(programaId, null, desde, hasta);

    public static Result<FiltrosDeAuditoria> PorPeriodo(Guid? programaId, string periodo, DateOnly inicio, DateOnly fin) =>
        string.IsNullOrWhiteSpace(periodo) ? ExportacionErrors.FiltrosInvalidos : Crear(programaId, periodo.Trim(), inicio, fin);

    private static Result<FiltrosDeAuditoria> Crear(Guid? programaId, string? periodo, DateOnly desde, DateOnly hasta)
    {
        if (programaId == Guid.Empty) return ExportacionErrors.FiltrosInvalidos;
        if (desde > hasta) return ExportacionErrors.RangoInvalido;
        if (hasta.DayNumber - desde.DayNumber > DiasMaximos) return ExportacionErrors.RangoDemasiadoLargo;
        return new FiltrosDeAuditoria(programaId, periodo, desde, hasta);
    }
}

/// <summary>Un documento de soporte que no se pudo recuperar del servicio de archivos (FA-2).</summary>
public sealed record DocumentoFaltante(string Tipo, string Referencia, string Motivo);

/// <summary>Lo que contiene el paquete generado: cantidades por sección y documentos faltantes.</summary>
public sealed record ManifiestoDeAuditoria(
    int Desembolsos, int Aportes, int DocumentosIncluidos, IReadOnlyList<DocumentoFaltante> Faltantes, long TamanoEnBytes);

public sealed class ExportacionParaAuditoria : RaizDeAgregado
{
    public static readonly TimeSpan VigenciaPorDefecto = TimeSpan.FromDays(7);

    private readonly List<DocumentoFaltante> _faltantes = new();

    private ExportacionParaAuditoria() { }

    public Guid Id { get; private set; }
    public UsuarioId SolicitanteId { get; private set; }
    public string SolicitanteRol { get; private set; } = string.Empty;
    public Guid? ProgramaId { get; private set; }
    public string? Periodo { get; private set; }
    public DateOnly Desde { get; private set; }
    public DateOnly Hasta { get; private set; }
    public EstadoDeExportacion Estado { get; private set; }
    public DateTimeOffset SolicitadaEn { get; private set; }
    public DateTimeOffset? TerminadaEn { get; private set; }
    public DateTimeOffset? VenceEn { get; private set; }
    public int Desembolsos { get; private set; }
    public int Aportes { get; private set; }
    public int DocumentosIncluidos { get; private set; }
    public long TamanoEnBytes { get; private set; }
    public string? Motivo { get; private set; }

    /// <summary>De qué exportación vencida sale esta, si se regeneró (FA-4).</summary>
    public Guid? RegeneradaDe { get; private set; }

    public IReadOnlyList<DocumentoFaltante> Faltantes => _faltantes.AsReadOnly();

    public FiltrosDeAuditoria Filtros => new(ProgramaId, Periodo, Desde, Hasta);

    /// <summary>La solicitud responde de inmediato; el paquete se arma en segundo plano (I-E1, CA-72.2).</summary>
    public static ExportacionParaAuditoria Solicitar(FiltrosDeAuditoria filtros, UsuarioId solicitante, string rol,
        DateTimeOffset ahora, Guid? regeneradaDe = null)
    {
        var exportacion = new ExportacionParaAuditoria
        {
            Id = Guid.NewGuid(),
            SolicitanteId = solicitante,
            SolicitanteRol = rol,
            ProgramaId = filtros.ProgramaId,
            Periodo = filtros.Periodo,
            Desde = filtros.Desde,
            Hasta = filtros.Hasta,
            Estado = EstadoDeExportacion.Solicitada,
            SolicitadaEn = ahora,
            RegeneradaDe = regeneradaDe
        };
        exportacion.Registrar(new ExportacionParaAuditoriaSolicitada(exportacion.Id, solicitante, filtros.ProgramaId,
            filtros.Periodo, filtros.Desde, filtros.Hasta, regeneradaDe, ahora));
        return exportacion;
    }

    /// <summary>El paquete quedó guardado; los faltantes no lo detienen (I-E4) y el enlace vence (FA-4).</summary>
    public Result Completar(ManifiestoDeAuditoria manifiesto, DateTimeOffset ahora, TimeSpan vigencia)
    {
        if (Estado != EstadoDeExportacion.Solicitada) return ExportacionErrors.YaTerminada;
        if (vigencia <= TimeSpan.Zero) return ExportacionErrors.VigenciaInvalida;

        Estado = EstadoDeExportacion.Generada;
        TerminadaEn = ahora;
        VenceEn = ahora + vigencia;
        Desembolsos = manifiesto.Desembolsos;
        Aportes = manifiesto.Aportes;
        DocumentosIncluidos = manifiesto.DocumentosIncluidos;
        TamanoEnBytes = manifiesto.TamanoEnBytes;
        _faltantes.Clear();
        _faltantes.AddRange(manifiesto.Faltantes);

        foreach (var faltante in manifiesto.Faltantes)
            Registrar(new DocumentoFaltanteEnExportacion(Id, faltante.Tipo, faltante.Referencia, faltante.Motivo, ahora));
        Registrar(new ExportacionParaAuditoriaGenerada(Id, SolicitanteId, ProgramaId, Periodo, Desde, Hasta,
            Desembolsos, Aportes, DocumentosIncluidos, _faltantes.Count, VenceEn.Value, ahora));
        return Result.Exito();
    }

    /// <summary>Sin desembolsos ni aportes no se genera archivo (I-E2, CA-72.3).</summary>
    public Result MarcarSinDatos(DateTimeOffset ahora)
    {
        if (Estado != EstadoDeExportacion.Solicitada) return ExportacionErrors.YaTerminada;
        Estado = EstadoDeExportacion.SinDatos;
        TerminadaEn = ahora;
        Motivo = ExportacionErrors.SinDatos.Descripcion;
        Registrar(new ExportacionParaAuditoriaSinDatos(Id, SolicitanteId, ProgramaId, Periodo, Desde, Hasta, ahora));
        return Result.Exito();
    }

    public Result Fallar(string motivo, DateTimeOffset ahora)
    {
        if (Estado != EstadoDeExportacion.Solicitada) return ExportacionErrors.YaTerminada;
        Estado = EstadoDeExportacion.Fallida;
        TerminadaEn = ahora;
        Motivo = string.IsNullOrWhiteSpace(motivo) ? "Error al generar el paquete." : motivo.Trim()[..Math.Min(motivo.Trim().Length, 500)];
        Registrar(new ExportacionParaAuditoriaFallida(Id, SolicitanteId, Motivo, ahora));
        return Result.Exito();
    }

    public bool EnlaceVigente(DateTimeOffset ahora) => Estado == EstadoDeExportacion.Generada && VenceEn > ahora;

    /// <summary>
    /// Vencido el enlace, se crea una exportación nueva con los mismos filtros; esta queda como estaba (FA-4). Una que
    /// falló también puede regenerarse.
    /// </summary>
    public Result<ExportacionParaAuditoria> Regenerar(UsuarioId solicitante, string rol, DateTimeOffset ahora)
    {
        if (solicitante != SolicitanteId) return ExportacionErrors.NoEncontrada;
        if (Estado == EstadoDeExportacion.Solicitada || EnlaceVigente(ahora)) return ExportacionErrors.TodaviaVigente;
        if (Estado == EstadoDeExportacion.SinDatos) return ExportacionErrors.SinDatos;
        return Solicitar(Filtros, solicitante, rol, ahora, Id);
    }
}

public static class ExportacionErrors
{
    public static readonly Error FiltrosInvalidos = new("Validacion.FiltrosDeAuditoriaInvalidos",
        "Elija un programa (o todos) y un periodo o un rango de fechas, no ambos.");
    public static readonly Error RangoInvalido =
        new("Validacion.RangoDeFechasInvalido", "La fecha inicial debe ser anterior o igual a la final.");
    public static readonly Error RangoDemasiadoLargo =
        new("Validacion.RangoDeFechasDemasiadoLargo", "El rango de fechas no puede superar diez años.");
    public static readonly Error VigenciaInvalida =
        new("Validacion.VigenciaInvalida", "La vigencia del enlace debe ser positiva.");
    public static readonly Error SinDatos =
        new("Exportacion.SinDatos", "No existen registros para los filtros seleccionados");
    public static readonly Error YaTerminada =
        new("Exportacion.YaTerminada", "La exportación ya terminó.");
    public static readonly Error NoEncontrada =
        new("Exportacion.ExportacionNoEncontrado", "La exportación no existe.");
    public static readonly Error TodaviaVigente =
        new("Exportacion.TodaviaVigente", "La exportación todavía está en curso o su enlace sigue vigente.");
    public static readonly Error EnlaceVencido = new("Exportacion.EnlaceVencido",
        "El enlace de descarga venció. Puede regenerar la exportación con los mismos filtros.");
    public static readonly Error NoGenerada =
        new("Exportacion.NoGenerada", "La exportación no tiene un paquete para descargar.");
}

public sealed record ExportacionParaAuditoriaSolicitada(
    Guid ExportacionParaAuditoriaId, UsuarioId SolicitanteId, Guid? ProgramaId, string? Periodo, DateOnly Desde, DateOnly Hasta,
    Guid? RegeneradaDe, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>Va a la bitácora con quién, cuándo y filtros (CA-72.5) y a Comunicaciones para avisar al solicitante (CA-72.2).</summary>
public sealed record ExportacionParaAuditoriaGenerada(
    Guid ExportacionParaAuditoriaId, UsuarioId SolicitanteId, Guid? ProgramaId, string? Periodo, DateOnly Desde, DateOnly Hasta,
    int Desembolsos, int Aportes, int Documentos, int DocumentosFaltantes, DateTimeOffset VenceEn,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record ExportacionParaAuditoriaSinDatos(
    Guid ExportacionParaAuditoriaId, UsuarioId SolicitanteId, Guid? ProgramaId, string? Periodo, DateOnly Desde, DateOnly Hasta,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record ExportacionParaAuditoriaFallida(
    Guid ExportacionParaAuditoriaId, UsuarioId SolicitanteId, string Motivo, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

public sealed record DocumentoFaltanteEnExportacion(
    Guid ExportacionParaAuditoriaId, string Tipo, string Referencia, string Motivo, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

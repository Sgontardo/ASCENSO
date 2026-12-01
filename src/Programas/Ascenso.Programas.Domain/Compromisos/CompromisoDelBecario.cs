using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Domain.Compromisos;

/// <summary>Estados del compromiso del becario (doc 10).</summary>
public enum EstadoCompromiso
{
    Pendiente,
    EnRevision,
    Aprobado,
    Rechazado
}

/// <summary>
/// Agregado CompromisoDelBecario (HU-35 FA-1, HU-37, HU-38). Solo existe si el programa exige compromiso; nace al
/// aceptar la oferta. Mientras no esté Aprobado no habilita desembolsos (RN-17, INV-COM-05).
/// </summary>
public sealed class CompromisoDelBecario : AggregateRoot
{
    private readonly List<VersionDelCompromiso> _versiones = new();

    public Guid Id { get; private set; }
    public Guid BecaId { get; private set; }
    public Guid BecarioId { get; private set; }
    public Guid OfertaId { get; private set; }
    public Guid ProgramaId { get; private set; }
    public Guid CoordinadorId { get; private set; }
    public string TextoDeObligaciones { get; private set; } = string.Empty;
    public DateTimeOffset FechaLimiteDeEntrega { get; private set; }
    public EstadoCompromiso Estado { get; private set; }
    public DateTimeOffset RequeridoEn { get; private set; }
    public bool AlertaDeVencimientoEmitida { get; private set; }
    public int Version { get; private set; }

    /// <summary>INV-COM-04: todas las versiones cargadas, de la primera a la última.</summary>
    public IReadOnlyList<VersionDelCompromiso> Versiones => _versiones.OrderBy(v => v.Numero).ToList().AsReadOnly();

    /// <summary>HU-37 FA-2: motivo del último rechazo, para mostrarlo en el aviso.</summary>
    public string? MotivoDelUltimoRechazo => Estado == EstadoCompromiso.Rechazado
        ? _versiones.OrderByDescending(v => v.Numero).FirstOrDefault()?.MotivoDeRechazo
        : null;

    /// <summary>RN-17 (INV-COM-05): solo un compromiso Aprobado habilita los desembolsos.</summary>
    public bool HabilitaDesembolsos => Estado == EstadoCompromiso.Aprobado;

    private CompromisoDelBecario() { }

    /// <summary>
    /// HU-35 FA-1: compromiso Pendiente con el texto configurado en el programa y la fecha límite de entrega al final
    /// del día (Caracas) de hoy más los días del programa.
    /// </summary>
    public static Result<CompromisoDelBecario> Requerir(Guid becaId, Guid becarioId, Guid ofertaId, Guid programaId, Guid coordinadorId,
        string textoDeObligaciones, int diasParaEntregar, DateTimeOffset ahora)
    {
        if (becaId == Guid.Empty || becarioId == Guid.Empty || ofertaId == Guid.Empty || programaId == Guid.Empty)
            return Result.Failure<CompromisoDelBecario>(CompromisoErrors.DatosIncompletos);
        if (string.IsNullOrWhiteSpace(textoDeObligaciones)) return Result.Failure<CompromisoDelBecario>(CompromisoErrors.TextoRequerido);
        if (diasParaEntregar <= 0) return Result.Failure<CompromisoDelBecario>(CompromisoErrors.PlazoInvalido);

        var dia = FechaDeCaracas.De(ahora).AddDays(diasParaEntregar);
        var compromiso = new CompromisoDelBecario
        {
            Id = Guid.NewGuid(),
            BecaId = becaId,
            BecarioId = becarioId,
            OfertaId = ofertaId,
            ProgramaId = programaId,
            CoordinadorId = coordinadorId,
            TextoDeObligaciones = textoDeObligaciones.Trim(),
            FechaLimiteDeEntrega = new DateTimeOffset(dia.Year, dia.Month, dia.Day, 23, 59, 59, FechaDeCaracas.Desfase),
            Estado = EstadoCompromiso.Pendiente,
            RequeridoEn = ahora,
            Version = 1
        };
        compromiso.Raise(new CompromisoRequerido(compromiso.Id, becaId, becarioId, ofertaId, programaId, coordinadorId,
            compromiso.FechaLimiteDeEntrega, ahora));
        return Result.Success(compromiso);
    }

    /// <summary>HU-37 paso 3 (INV-COM-01, FA-4): ¿puede este becario cargar ahora? Se valida antes de subir el archivo.</summary>
    public Result PuedeCargar(Guid becarioId)
    {
        if (becarioId != BecarioId) return Result.Failure(CompromisoErrors.NoEsDelBecario);
        return Estado switch
        {
            EstadoCompromiso.EnRevision => Result.Failure(CompromisoErrors.EnRevision),
            EstadoCompromiso.Aprobado => Result.Failure(CompromisoErrors.YaAprobado),
            _ => Result.Success()
        };
    }

    /// <summary>
    /// HU-37 paso 5 (CA-37.1, CA-37.2): versión nueva y estado En revisión. Pasada la fecha límite todavía se puede
    /// cargar mientras el Coordinador no dé de baja la beca (FA-3).
    /// </summary>
    public Result Cargar(Guid becarioId, ArchivoFirmado archivo, DateTimeOffset ahora)
    {
        ArgumentNullException.ThrowIfNull(archivo);
        var puede = PuedeCargar(becarioId);
        if (puede.EsFallo) return puede;

        var version = VersionDelCompromiso.Nueva(Id, _versiones.Count + 1, archivo, ahora);
        _versiones.Add(version);
        Estado = EstadoCompromiso.EnRevision;
        Version++;
        Raise(new CompromisoCargado(Id, BecaId, BecarioId, ProgramaId, CoordinadorId, version.Numero, archivo.Ruta, ahora));
        return Result.Success();
    }

    /// <summary>HU-38 (CA-38.1, INV-COM-02, INV-COM-06): solo En revisión; Aprobado es definitivo y habilita desembolsos.</summary>
    public Result Aprobar(Guid coordinadorId, DateTimeOffset ahora)
    {
        if (Estado != EstadoCompromiso.EnRevision) return Result.Failure(CompromisoErrors.NoEstaEnRevision);   // CA-38.5

        UltimaVersion().Revisar(ResultadoDeRevision.Aprobada, null, coordinadorId, ahora);
        Estado = EstadoCompromiso.Aprobado;
        Version++;
        Raise(new CompromisoAprobado(Id, BecaId, BecarioId, ProgramaId, coordinadorId, ahora));
        return Result.Success();
    }

    /// <summary>HU-38 FA-1/FA-2 (CA-38.3, CA-38.4, INV-COM-03): rechazo con motivo obligatorio; los desembolsos siguen bloqueados.</summary>
    public Result Rechazar(Guid coordinadorId, string? motivo, DateTimeOffset ahora)
    {
        if (Estado != EstadoCompromiso.EnRevision) return Result.Failure(CompromisoErrors.NoEstaEnRevision);
        var texto = motivo?.Trim();
        if (string.IsNullOrEmpty(texto)) return Result.Failure(CompromisoErrors.MotivoObligatorio);
        if (texto.Length > 1_000) return Result.Failure(CompromisoErrors.MotivoDemasiadoLargo);

        UltimaVersion().Revisar(ResultadoDeRevision.Rechazada, texto, coordinadorId, ahora);
        Estado = EstadoCompromiso.Rechazado;
        Version++;
        Raise(new CompromisoRechazado(Id, BecaId, BecarioId, ProgramaId, coordinadorId, texto, FechaLimiteDeEntrega, ahora));
        return Result.Success();
    }

    private VersionDelCompromiso UltimaVersion() => _versiones.OrderByDescending(v => v.Numero).First();

    /// <summary>
    /// HU-37 FA-3 (CA-37.4, INV-COM-07): si sigue sin entregarse (Pendiente o Rechazado) y la fecha límite pasó, alerta
    /// al Coordinador una sola vez. Devuelve si emitió la alerta.
    /// </summary>
    public bool AlertarVencimiento(DateTimeOffset ahora)
    {
        if (AlertaDeVencimientoEmitida || ahora <= FechaLimiteDeEntrega) return false;
        if (Estado is not (EstadoCompromiso.Pendiente or EstadoCompromiso.Rechazado)) return false;

        AlertaDeVencimientoEmitida = true;
        Version++;
        Raise(new CompromisoNoEntregadoATiempo(Id, BecaId, BecarioId, ProgramaId, CoordinadorId, FechaLimiteDeEntrega, ahora));
        return true;
    }
}

/// <summary>HU-35 FA-1: compromiso Pendiente; el Área 6 avisa al becario que debe cargarlo (HU-37).</summary>
public sealed record CompromisoRequerido(
    Guid CompromisoId,
    Guid BecaId,
    Guid BecarioId,
    Guid OfertaId,
    Guid ProgramaId,
    Guid CoordinadorId,
    DateTimeOffset FechaLimiteDeEntrega,
    DateTimeOffset OcurridoEn) : DomainEvent(OcurridoEn);

public static class CompromisoErrors
{
    public static readonly Error NoEncontrado = new("Compromiso.NoEncontrado",
        "La beca no tiene compromiso: su programa no lo exige o la beca no es suya.");

    public static readonly Error NoEsDelBecario = new("Compromiso.NoEsDelBecario", "El compromiso no es suyo.");

    public static readonly Error EnRevision = new("Compromiso.EnRevision",
        "El compromiso ya está en revisión: podrá cargar otra versión cuando el Coordinador lo resuelva.");

    public static readonly Error YaAprobado = new("Compromiso.YaAprobado", "El compromiso ya fue aprobado.");

    public static readonly Error ArchivoInvalido = new("Compromiso.ArchivoInvalido",
        "El compromiso firmado debe ser un PDF, JPG o PNG de hasta 10 MB.");

    public static readonly Error NoEstaEnRevision = new("Compromiso.NoEstaEnRevision",
        "Solo se aprueba o rechaza un compromiso En revisión (cargado y sin decidir).");

    public static readonly Error MotivoObligatorio = new("Compromiso.MotivoObligatorio",
        "El rechazo del compromiso exige un motivo.");

    public static readonly Error MotivoDemasiadoLargo = new("Compromiso.MotivoDemasiadoLargo",
        "El motivo del rechazo admite hasta 1.000 caracteres.");

    public static readonly Error ConflictoDeInteres = new("Compromiso.ConflictoDeInteres",
        "Declaró conflicto de interés con este becario: otra persona debe decidir sobre su compromiso.");

    public static readonly Error ArchivoNoGuardado = new("Compromiso.ArchivoNoGuardado",
        "No se pudo guardar el compromiso firmado; intente de nuevo.");

    public static readonly Error BecaNoOtorgada = new("Compromiso.BecaNoOtorgada",
        "La beca ya no está Otorgada: no se puede cargar el compromiso.");

    public static readonly Error BecaNoEncontrada = new("Compromiso.BecaNoEncontrada",
        "No existe una oferta aceptada para la beca indicada.");

    public static readonly Error DatosIncompletos = new("Compromiso.DatosIncompletos",
        "El compromiso necesita la beca, el becario, la oferta y el programa.");

    public static readonly Error TextoRequerido = new("Compromiso.TextoRequerido",
        "El programa no tiene configurado el texto del compromiso.");

    public static readonly Error PlazoInvalido = new("Compromiso.PlazoInvalido",
        "El programa debe indicar los días para entregar el compromiso.");
}

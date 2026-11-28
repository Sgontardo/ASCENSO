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
    public int Version { get; private set; }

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
    public static readonly Error DatosIncompletos = new("Compromiso.DatosIncompletos",
        "El compromiso necesita la beca, el becario, la oferta y el programa.");

    public static readonly Error TextoRequerido = new("Compromiso.TextoRequerido",
        "El programa no tiene configurado el texto del compromiso.");

    public static readonly Error PlazoInvalido = new("Compromiso.PlazoInvalido",
        "El programa debe indicar los días para entregar el compromiso.");
}

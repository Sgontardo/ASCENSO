using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Becarios;

/// <summary>
/// HU-35 (doc 11): identidad estable del beneficiario, la persona que aceptó al menos una oferta. Uno por postulante
/// (INV-BCR-01); nace solo por una oferta Aceptada (INV-BCR-02); la identificación no cambia (INV-BCR-03).
/// </summary>
public sealed class Becario : AggregateRoot
{
    public Guid Id { get; private set; }
    public Guid PostulanteId { get; private set; }
    public Guid UsuarioId { get; private set; }
    public string Identificacion { get; private set; } = string.Empty;
    public Guid OfertaDeOrigenId { get; private set; }
    public DateTimeOffset HabilitadoEn { get; private set; }
    /// <summary>Nombre del postulante cuando se conoce (HU-68); dato opcional, sin datos sensibles (RD-25).</summary>
    public string? Nombre { get; private set; }

    private Becario() { }

    public static Result<Becario> Habilitar(Guid postulanteId, Guid usuarioId, string identificacion, Guid ofertaDeOrigen,
        DateTimeOffset ahora, string? nombre = null)
    {
        if (postulanteId == Guid.Empty || usuarioId == Guid.Empty || ofertaDeOrigen == Guid.Empty)
            return Result.Failure<Becario>(BecarioErrors.DatosIncompletos);
        if (string.IsNullOrWhiteSpace(identificacion)) return Result.Failure<Becario>(BecarioErrors.IdentificacionRequerida);

        var nombreLimpio = string.IsNullOrWhiteSpace(nombre) ? null : nombre.Trim();
        var becario = new Becario
        {
            Id = Guid.NewGuid(),
            PostulanteId = postulanteId,
            UsuarioId = usuarioId,
            Identificacion = identificacion.Trim(),
            OfertaDeOrigenId = ofertaDeOrigen,
            HabilitadoEn = ahora,
            Nombre = nombreLimpio
        };
        becario.Raise(new BecarioHabilitado(becario.Id, postulanteId, usuarioId, ofertaDeOrigen, ahora, nombreLimpio));
        return Result.Success(becario);
    }
}

/// <summary>HU-35 paso 8: el usuario pasa a ser Becario/a (el Área 7 agrega el rol al recibir el evento).</summary>
public sealed record BecarioHabilitado(Guid BecarioId, Guid PostulanteId, Guid UsuarioId, Guid OfertaId,
    DateTimeOffset OcurridoEn, string? Nombre = null)
    : DomainEvent(OcurridoEn);

public static class BecarioErrors
{
    public static readonly Error DatosIncompletos = new("Becario.DatosIncompletos",
        "Para habilitar al becario se necesitan el postulante, el usuario y la oferta aceptada.");

    public static readonly Error IdentificacionRequerida = new("Becario.IdentificacionRequerida",
        "Para habilitar al becario se necesita su identificación.");
}

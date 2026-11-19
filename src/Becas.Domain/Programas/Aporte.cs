using Becas.Domain.Shared;

namespace Becas.Domain.Programas;

/// <summary>
/// DTO de creación para un aporte al registrar el programa.
/// Se pasa al método fábrica del agregado; no es una entidad de dominio.
/// </summary>
public sealed record NuevoAporte(Guid DonanteId, Dinero Monto);

/// <summary>
/// Entidad hija inmutable que representa un aporte económico de un donante al programa (RD-10).
/// No expone setters ni métodos de borrado; los ajustes posteriores corresponden a HU-29.
/// </summary>
public sealed class Aporte
{
    public Guid Id { get; }
    public Guid ProgramaId { get; }
    public Guid DonanteId { get; }
    public Dinero Monto { get; }
    public DateTimeOffset FechaRegistro { get; }

    private Aporte(Guid id, Guid programaId, Guid donanteId, Dinero monto, DateTimeOffset fechaRegistro)
    {
        Id = id;
        ProgramaId = programaId;
        DonanteId = donanteId;
        Monto = monto;
        FechaRegistro = fechaRegistro;
    }

    /// <summary>
    /// Crea un <see cref="Aporte"/> válido. El monto debe ser > 0 (FA-2).
    /// </summary>
    internal static Result<Aporte> Crear(Guid programaId, Guid donanteId, Dinero monto, DateTimeOffset ahora)
    {
        if (monto.Valor <= 0)
            return Result.Failure<Aporte>(ProgramaErrors.SinAportes);

        return Result.Success(new Aporte(Guid.NewGuid(), programaId, donanteId, monto, ahora));
    }
}

using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Recordatorios;

namespace Ascenso.Comunicaciones.Application.Recordatorios;

public interface IPlazosRepository
{
    Task<Plazo?> ObtenerAsync(PlazoId id, CancellationToken ct = default);

    /// <summary>Plazos de ese tipo y referencia que siguen Pendientes (normalmente uno).</summary>
    Task<IReadOnlyList<Plazo>> PendientesDeAsync(TipoDePlazo tipo, Guid referenciaId, CancellationToken ct = default);

    void Agregar(Plazo plazo);
}

public interface IPoliticasDeComunicacionRepository
{
    Task<PoliticaDeComunicacion?> ObtenerAsync(Guid programaId, CancellationToken ct = default);
    void Agregar(PoliticaDeComunicacion politica);
}

public interface ILecturaDePlazos
{
    /// <summary>Ids de los plazos Pendientes cuya fecha límite no pasó (para el proceso diario).</summary>
    Task<IReadOnlyList<PlazoId>> PendientesAsync(DateTimeOffset ahora, CancellationToken ct = default);
}

/// <summary>Fechas en la zona horaria de la Fundación (las antelaciones se cuentan en días de la Fundación).</summary>
public interface IHorarioDeLaFundacion
{
    DateOnly Hoy { get; }
    DateTimeOffset ALaHoraLocal(DateTimeOffset momento);
}

public sealed record PoliticaDeComunicacionDto(Guid ProgramaId, IReadOnlyList<int> AntelacionesDeHoy,
    IReadOnlyList<int> Antelaciones, DateOnly? VigenteDesde);

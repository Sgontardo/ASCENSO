namespace Ascenso.Programas.Application.Programas.Abstractions;

/// <summary>Carrera incluida en el convenio de una universidad aliada.</summary>
public sealed record CarreraDelConvenioDto(Guid CarreraId, string Nombre);

/// <summary>Universidad aliada con convenio Vigente y las carreras de su convenio (CA-27.2, CA-27.3).</summary>
public sealed record UniversidadConConvenioVigente(
    Guid UniversidadId,
    string Nombre,
    IReadOnlyList<CarreraDelConvenioDto> Carreras);

/// <summary>
/// Puerto de salida hacia el catálogo de universidades aliadas (HU-30). Devuelve solo las de convenio
/// Vigente. Hasta que exista la HU-30, Infraestructura registra un adaptador simulado únicamente en
/// Development y pruebas (design HU-27, decisión 4).
/// </summary>
public interface IUniversidadesElegiblesReader
{
    Task<IReadOnlyList<UniversidadConConvenioVigente>> ObtenerAsync(CancellationToken ct = default);
}

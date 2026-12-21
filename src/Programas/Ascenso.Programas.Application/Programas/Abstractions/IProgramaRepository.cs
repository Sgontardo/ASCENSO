using Ascenso.Programas.Domain.Programas;

namespace Ascenso.Programas.Application.Programas.Abstractions;

public interface IProgramaRepository
{
    Task AgregarAsync(ProgramaDeBeca programa, CancellationToken ct = default);
    Task<ProgramaDeBeca?> ObtenerPorIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>HU-33 (paso 2, FA-3): carga el programa con bloqueo de fila (FOR UPDATE) dentro de la transacción.</summary>
    Task<ProgramaDeBeca?> ObtenerParaReservarAsync(Guid id, CancellationToken ct = default);
    Task<bool> ExisteNombreAsync(Guid periodoInicioId, string nombre, CancellationToken ct = default);

    /// <summary>
    /// HU-28: programas en Pendiente de aprobación, del envío más antiguo al más reciente (bandeja de la Dirección).
    /// </summary>
    Task<IReadOnlyList<ProgramaDeBeca>> ObtenerPendientesDeAprobacionAsync(CancellationToken ct = default);

    /// <summary>Aperturas académicas (§2.2): programas Vigentes con su configuración cargada.</summary>
    Task<IReadOnlyList<ProgramaDeBeca>> ObtenerVigentesConConfiguracionAsync(CancellationToken ct = default);
}

public interface IProgramaDeBecaRepository : IProgramaRepository
{
}

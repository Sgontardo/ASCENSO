using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>
/// Estado de la beca consultado en Seguimiento (Área 5) justo antes de confirmar un pago (RD-13).
/// Es una lectura puntual, no la réplica local: el dominio solo la evalúa.
/// </summary>
public sealed record EstadoBecaParaPagos(BecaId BecaId, EstadoDeBecaParaCalendario Estado, string? Motivo = null)
{
    /// <summary>Solo una beca Activa o Renovada admite confirmar pagos.</summary>
    public bool EstaHabilitada => Estado.PermiteProgramar();
}
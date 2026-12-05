using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>Estado de la beca tal como lo necesita el calendario (el dueño es Seguimiento, Área 5).</summary>
public enum EstadoDeBecaParaCalendario
{
    Otorgada = 1,
    Activa,
    Renovada,
    Suspendida,
    Concluida,
    Revocada
}

public static class EstadoDeBecaParaCalendarioExtensions
{
    public static bool PermiteProgramar(this EstadoDeBecaParaCalendario estado) =>
        estado is EstadoDeBecaParaCalendario.Activa or EstadoDeBecaParaCalendario.Renovada;
}

/// <summary>Lo arma el handler con la réplica de la beca y los datos de pago; el dominio solo lo evalúa (INV-CAL-03).</summary>
public sealed record CondicionesParaProgramar(
    BecaId BecaId,
    BecarioId BecarioId,
    EstadoDeBecaParaCalendario EstadoDeLaBeca,
    bool CompromisoExigido,
    bool CompromisoAprobado,
    bool DatosDePagoDisponibles)
{
    public bool CompromisoSatisfecho => !CompromisoExigido || CompromisoAprobado;
}

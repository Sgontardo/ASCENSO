namespace Ascenso.GestionDeBecas.Domain.Comun;

public static class ContextoDeDecisionErrors
{
    public static readonly Error ActorRequerido =
        new("ContextoDeDecision.ActorRequerido", "Toda decisión debe identificar al actor que la toma.");

    public static readonly Error RolRequerido =
        new("ContextoDeDecision.RolRequerido", "Toda decisión debe indicar el rol del actor.");

    public static readonly Error InstanteRequerido =
        new("ContextoDeDecision.InstanteRequerido", "Toda decisión debe registrar el instante en que ocurre.");

    public static readonly Error JustificacionRequerida =
        new("ContextoDeDecision.JustificacionRequerida", "Toda decisión debe tener una justificación.");
}

/// <summary>
/// Quién decide, con qué rol, cuándo y por qué (INV-BEC-12, RN-03). Acompaña a todo cambio de estado
/// y se registra en la bitácora inmutable. <see cref="Rol"/> es texto libre no vacío para admitir roles
/// de Keycloak y orígenes internos ("Sistema", "Integracion") sin acoplar el dominio.
/// Propio de este contexto: aún no existe en Ascenso.Desembolsos (decisión 10).
/// </summary>
public sealed record ContextoDeDecision
{
    private ContextoDeDecision(Guid actorId, string rol, DateTimeOffset instante, string justificacion)
    {
        ActorId = actorId;
        Rol = rol;
        Instante = instante;
        Justificacion = justificacion;
    }

    public Guid ActorId { get; }
    public string Rol { get; }
    public DateTimeOffset Instante { get; }
    public string Justificacion { get; }

    public static Result<ContextoDeDecision> Crear(Guid actorId, string? rol, DateTimeOffset instante, string? justificacion)
    {
        if (actorId == Guid.Empty)
            return ContextoDeDecisionErrors.ActorRequerido;
        if (string.IsNullOrWhiteSpace(rol))
            return ContextoDeDecisionErrors.RolRequerido;
        if (instante == default)
            return ContextoDeDecisionErrors.InstanteRequerido;
        if (string.IsNullOrWhiteSpace(justificacion))
            return ContextoDeDecisionErrors.JustificacionRequerida;

        return new ContextoDeDecision(actorId, rol.Trim(), instante, justificacion.Trim());
    }
}

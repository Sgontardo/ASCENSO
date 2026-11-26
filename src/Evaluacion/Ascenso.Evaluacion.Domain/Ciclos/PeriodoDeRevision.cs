using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Ciclos;

/// <summary>Fecha límite de revisión del ciclo: posterior al momento en que se fija (HU-16 paso 2, RD-47).</summary>
public sealed record FechaLimite
{
    private FechaLimite(DateTimeOffset valor) => Valor = valor;

    public DateTimeOffset Valor { get; }

    public static Result<FechaLimite> Crear(DateTimeOffset valor, DateTimeOffset ahora) =>
        valor > ahora ? new FechaLimite(valor) : CicloErrors.FechaLimiteNoFutura;

    /// <summary>Vigente mientras no haya llegado: <see cref="Valor"/> posterior a <paramref name="ahora"/> (RD-94).</summary>
    public bool EstaVigente(DateTimeOffset ahora) => Valor > ahora;

    public override string ToString() => Valor.ToString("O");
}

/// <summary>Estados del periodo de revisión: NoIniciado → Abierto (primera asignación) → Cerrado (HU-19).</summary>
public enum EstadoPeriodo
{
    NoIniciado = 1,
    Abierto = 2,
    Cerrado = 3
}

/// <summary>
/// Tiempo entre la primera asignación y el cierre que declara el Coordinador. La fecha límite se fija al
/// abrirlo y no cambia; al vencer se alerta, pero el periodo no se cierra solo (02-lenguaje-ubicuo).
/// </summary>
public sealed record PeriodoDeRevision
{
    private PeriodoDeRevision() { } // EF Core

    private PeriodoDeRevision(EstadoPeriodo estado, FechaLimite? fechaLimite, DateTimeOffset? fechaDeCierre)
    {
        Estado = estado;
        FechaLimite = fechaLimite;
        FechaDeCierre = fechaDeCierre;
    }

    public EstadoPeriodo Estado { get; private set; }
    public FechaLimite? FechaLimite { get; private set; }
    public DateTimeOffset? FechaDeCierre { get; private set; }

    public bool EstaAbierto => Estado == EstadoPeriodo.Abierto;
    public bool EstaCerrado => Estado == EstadoPeriodo.Cerrado;

    public static PeriodoDeRevision NoIniciado() => new(EstadoPeriodo.NoIniciado, null, null);

    /// <summary>La primera asignación abre el periodo con su fecha límite (RD-06, RD-47).</summary>
    internal PeriodoDeRevision Abrir(FechaLimite fechaLimite) => new(EstadoPeriodo.Abierto, fechaLimite, null);

    /// <summary>Cierre de la revisión. Interno hasta que la HU-19 agregue <c>CerrarPeriodoDeRevision</c>.</summary>
    internal PeriodoDeRevision Cerrar(DateTimeOffset fecha) => new(EstadoPeriodo.Cerrado, FechaLimite, fecha);
}

/// <summary>
/// Autorización justificada del Coordinador para que una postulación tenga una sola evaluación válida
/// (HU-16 FA-1, RD-53). Una por postulación y ciclo.
/// </summary>
public sealed record ExcepcionDeEvaluadorUnico(
    PostulacionId PostulacionId,
    Justificacion Justificacion,
    UsuarioId CoordinadorId,
    DateTimeOffset AutorizadaEn);

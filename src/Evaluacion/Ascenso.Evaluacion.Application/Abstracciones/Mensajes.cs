namespace Ascenso.Evaluacion.Application.Abstracciones;

/// <summary>
/// Comando: modifica estado. Pasa por <c>TransaccionBehavior</c>, que guarda el cambio, la bitácora y el
/// outbox en una sola transacción (D-A2-01, D-A2-03).
/// </summary>
public interface IComando { }

/// <summary>Consulta: solo lee, sobre el modelo de lectura y sin transacción (CQRS).</summary>
public interface IConsulta { }

/// <summary>
/// Request que actúa sobre un programa: <c>AlcanceDelProgramaBehavior</c> verifica que el programa esté
/// a cargo del usuario actual antes de ejecutarlo (CA-14.5, D-A2-06).
/// </summary>
public interface IRequiereProgramaACargo
{
    Guid ProgramaId { get; }
}

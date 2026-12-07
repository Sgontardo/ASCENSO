namespace Ascenso.Administracion.Application.Abstracciones;

/// <summary>
/// Comando: modifica estado. Pasa por <c>TransaccionBehavior</c>, que guarda el cambio, la bitácora y el
/// outbox en una sola transacción.
/// </summary>
public interface IComando { }

/// <summary>Consulta: solo lee, sobre el modelo de lectura y sin transacción (CQRS).</summary>
public interface IConsulta { }

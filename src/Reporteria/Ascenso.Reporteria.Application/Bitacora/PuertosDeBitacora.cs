using Ascenso.Reporteria.Domain.Bitacora;

namespace Ascenso.Reporteria.Application.Bitacora;

/// <summary>Cadena de la bitácora consolidada: solo agrega y consulta; no existe edición ni borrado (I-B1).</summary>
public interface ICadenaDeBitacora
{
    Task<bool> ExisteAsync(Guid claveDeIdempotencia, CancellationToken ct = default);

    /// <summary>
    /// Sella la entrada como el siguiente registro de la cadena y la deja lista para guardarse con la transacción en
    /// curso. La obtención del último sello se serializa, así que dos registros nunca comparten secuencia.
    /// </summary>
    Task<RegistroDeBitacora> AgregarAsync(EntradaDeBitacora entrada, CancellationToken ct = default);
}

/// <summary>Lectura de la cadena en orden de secuencia, por tramos.</summary>
public interface ILecturaDeLaCadena
{
    Task<IReadOnlyList<RegistroDeBitacora>> TramoAsync(long despuesDeSecuencia, int tamano, CancellationToken ct = default);
}

/// <summary>Eventos de integración que este servicio publica por su outbox, en la misma transacción.</summary>
public interface IAvisosDeIntegracion
{
    void Encolar(string tipo, object contenido);
}

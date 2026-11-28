namespace Ascenso.Programas.Application.Abstractions;

/// <summary>
/// Acciones que deshacen efectos fuera de la base de datos (p. ej. un documento ya guardado en Firebase) si la
/// transacción del caso de uso no se confirma (D-A3-02; design HU-30, decisión 3). Las ejecuta
/// <c>TransaccionBehavior</c> al revertir; si la transacción se confirma, se descartan.
/// </summary>
public interface ICompensaciones
{
    void Agregar(Func<CancellationToken, Task> compensacion);
    Task EjecutarAsync(CancellationToken ct);
}

/// <summary>Registro de compensaciones de la solicitud actual (scoped).</summary>
public sealed class Compensaciones : ICompensaciones
{
    private readonly List<Func<CancellationToken, Task>> _pendientes = [];

    public void Agregar(Func<CancellationToken, Task> compensacion) => _pendientes.Add(compensacion);

    public async Task EjecutarAsync(CancellationToken ct)
    {
        foreach (var compensacion in Enumerable.Reverse(_pendientes))
        {
            try
            {
                await compensacion(ct);
            }
            catch
            {
                // Una compensación fallida no debe ocultar el error original de la operación.
            }
        }

        _pendientes.Clear();
    }
}

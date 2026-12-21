using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Domain.Comun;
using Ascenso.Reporteria.Infrastructure.Almacenamiento;

namespace Ascenso.Reporteria.Integration.Tests.Apoyo;

/// <summary>Almacén de archivos de prueba con el mismo contrato que Firebase y fallas controladas.</summary>
public sealed class AlmacenDeArchivosDePrueba : IAlmacenDeArchivos
{
    private readonly AlmacenDeArchivosEnMemoria _memoria = new();
    private readonly List<string> _rutas = new();
    private readonly List<string> _eliminadas = new();

    public bool FallarGuardar { get; set; }
    public bool FallarLeer { get; set; }
    public bool FallarEliminar { get; set; }

    public IReadOnlyList<string> Rutas
    {
        get
        {
            lock (_rutas) return _rutas.ToList();
        }
    }

    public IReadOnlyList<string> Eliminadas
    {
        get
        {
            lock (_eliminadas) return _eliminadas.ToList();
        }
    }

    public Task<Result> GuardarAsync(string ruta, byte[] contenido, string tipoDeContenido, CancellationToken ct = default)
    {
        if (FallarGuardar) return Task.FromResult(Result.Fallo(AlmacenDeArchivosErrors.NoDisponible));
        lock (_rutas) _rutas.Add(ruta);
        return _memoria.GuardarAsync(ruta, contenido, tipoDeContenido, ct);
    }

    public Task<Result<byte[]?>> LeerAsync(string ruta, CancellationToken ct = default) =>
        FallarLeer
            ? Task.FromResult(Result.Fallo<byte[]?>(AlmacenDeArchivosErrors.NoDisponible))
            : _memoria.LeerAsync(ruta, ct);

    public Task<Result> EliminarAsync(string ruta, CancellationToken ct = default)
    {
        if (FallarEliminar) return Task.FromResult(Result.Fallo(AlmacenDeArchivosErrors.NoDisponible));
        lock (_eliminadas) _eliminadas.Add(ruta);
        return _memoria.EliminarAsync(ruta, ct);
    }
}

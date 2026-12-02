using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Documentos;
using Microsoft.Extensions.Logging;

namespace Ascenso.Postulaciones.Infrastructure.Trabajos;

public sealed class LimpiarArchivosHuerfanosJob(IRepositorioDeDocumentos repositorio, IAlmacenDeArchivos almacen,
    IReloj reloj, ILogger<LimpiarArchivosHuerfanosJob> log)
{
    public const string Id = "limpiar-archivos-huerfanos";

    public async Task EjecutarAsync(CancellationToken ct)
    {
        var pendientes = await repositorio.RutasHuerfanasAsync(reloj.AhoraUtc.Subtract(GestionDeDocumentos.EsperaDeLimpieza), ct);
        foreach (var ruta in pendientes)
        {
            try
            {
                await almacen.EliminarAsync(ruta, ct);
                await repositorio.QuitarHuerfanoAsync(ruta, ct);
            }
            catch (AlmacenDeArchivosNoDisponible)
            {
                log.LogWarning("El almacén no permitió limpiar un archivo de carga pendiente.");
            }
        }
    }
}

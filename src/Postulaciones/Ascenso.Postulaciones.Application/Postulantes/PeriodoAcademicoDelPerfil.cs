using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;

namespace Ascenso.Postulaciones.Application.Postulantes;

internal static class PeriodoAcademicoDelPerfil
{
    private static readonly Error NoDisponible = Error.ServicioNoDisponible(
        "Area7.NoDisponible",
        "El servicio de calendario académico no está disponible en este momento.");

    public static async Task<Result<string>> ConsultarAsync(
        ICalendarioAcademico calendario, CancellationToken cancellationToken)
    {
        try
        {
            var periodo = (await calendario.PeriodoActualAsync(cancellationToken))?.Trim();
            if (string.IsNullOrEmpty(periodo))
                return NoDisponible;

            return periodo;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested
            && (ex is HttpRequestException or TaskCanceledException or TimeoutException))
        {
            return NoDisponible;
        }
    }
}

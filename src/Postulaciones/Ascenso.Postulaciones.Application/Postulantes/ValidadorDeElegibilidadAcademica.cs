using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;

namespace Ascenso.Postulaciones.Application.Postulantes;

internal static class ValidadorDeElegibilidadAcademica
{
    public static async Task<Result> ValidarAsync(
        IConvenios convenios,
        Guid universidadId,
        Guid carreraId,
        CancellationToken cancellationToken)
    {
        IReadOnlyList<UniversidadConvenioDto> universidades;
        try
        {
            universidades = await convenios.UniversidadesConConvenioVigenteAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return Result.Fallo(Error.ServicioNoDisponible(
                "Area3.NoDisponible",
                "El servicio de convenios académicos no está disponible en este momento."));
        }

        var universidad = universidades.FirstOrDefault(u => u.Id == universidadId);
        if (universidad is null || !string.Equals(universidad.EstadoConvenio, "Vigente", StringComparison.OrdinalIgnoreCase))
            return Result.Fallo(PostulanteErrors.UniversidadOCarreraNoElegible);

        IReadOnlyList<CarreraElegibleDto>? carreras;
        try
        {
            carreras = await convenios.CarrerasElegiblesAsync(universidadId, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return Result.Fallo(Error.ServicioNoDisponible(
                "Area3.NoDisponible",
                "El servicio de convenios académicos no está disponible en este momento."));
        }

        if (carreras is null || !carreras.Any(c => c.Id == carreraId))
            return Result.Fallo(PostulanteErrors.UniversidadOCarreraNoElegible);

        return Result.Exito();
    }
}

using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.DobleBeneficio;
using Ascenso.Postulaciones.Domain.Postulantes;

namespace Ascenso.Postulaciones.Application.DobleBeneficio;

public sealed record VerificacionDobleBeneficioDto(
    bool Permitido,
    bool ConAcumulacion,
    Guid? BecaAcumuladaId);

public sealed class VerificadorDeDobleBeneficio(
    IRepositorioDePostulantes postulantes,
    ICiclosLectura ciclos,
    IHistorialDeBecas historialDeBecas,
    IProgramas programas,
    IRegistroDeBitacora bitacora,
    IReloj reloj)
{
    public async Task<Result<VerificacionDobleBeneficioDto>> VerificarAsync(
        PostulanteId postulanteId,
        Guid cicloId,
        bool registrarBloqueo,
        CancellationToken cancellationToken = default)
    {
        var postulante = await postulantes.ObtenerPorIdAsync(postulanteId, cancellationToken);
        if (postulante is null)
            return PostulanteErrors.NoEncontrado;

        var ciclo = await ciclos.ObtenerCicloAsync(cicloId, cancellationToken);
        if (ciclo is null)
            return Error.NoEncontrado("Ciclo.NoEncontrado", "No se encontró el ciclo de postulación.");

        IReadOnlyList<BecaExistente> becas;
        ProgramaResumenDto? programa;
        try
        {
            becas = await historialDeBecas.BecasPorIdentificacionAsync(postulante.Identificacion, cancellationToken);
            programa = await programas.ObtenerProgramaAsync(ciclo.ProgramaId, cancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return Error.ServicioNoDisponible(
                "DobleBeneficio.VerificacionNoDisponible",
                "La verificación de doble beneficio no está disponible en este momento; puede reintentar.");
        }

        if (programa is null)
            return Error.NoEncontrado("Programa.NoEncontrado", "No se encontró el programa del ciclo.");

        var destino = new DestinoDePostulacion(
            programa.Id,
            ciclo.PeriodoAcademico,
            programa.Cobertura,
            programa.PermiteAcumulacion);

        var evaluacion = PoliticaDobleBeneficio.Evaluar(becas, destino);
        if (!evaluacion.Permitido)
        {
            if (registrarBloqueo)
            {
                await bitacora.RegistrarBloqueoDobleBeneficioAsync(
                    postulante.Id.Valor,
                    postulante.CuentaId.Valor,
                    programa.Id,
                    ciclo.Id,
                    evaluacion.BecaCausanteId!.Value,
                    evaluacion.ReglaBloqueo!.Value,
                    reloj.AhoraUtc,
                    cancellationToken);
            }

            return Error.ReglaDeNegocio(
                "DobleBeneficio.Bloqueado",
                evaluacion.MensajeBloqueo!);
        }

        return new VerificacionDobleBeneficioDto(
            true,
            evaluacion.ConAcumulacion,
            evaluacion.BecaCausanteId);
    }
}

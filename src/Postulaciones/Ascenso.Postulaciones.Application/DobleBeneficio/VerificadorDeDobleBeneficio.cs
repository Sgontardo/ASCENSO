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
    private static readonly Error NoDisponible = Error.ServicioNoDisponible(
        "DobleBeneficio.VerificacionNoDisponible",
        "La verificación de doble beneficio no está disponible en este momento; puede reintentar.");

    public async Task<Result<VerificacionDobleBeneficioDto>> VerificarAsync(
        PostulanteId postulanteId,
        Guid cicloId,
        bool registrarBloqueo,
        CancellationToken cancellationToken = default)
    {
        var postulante = await postulantes.ObtenerPorIdAsync(postulanteId, cancellationToken);
        if (postulante is null)
            return PostulanteErrors.NoEncontrado;

        return await VerificarAsync(postulante, cicloId, registrarBloqueo, cancellationToken);
    }

    internal async Task<Result<VerificacionDobleBeneficioDto>> VerificarAsync(
        Postulante postulante, Guid cicloId, bool registrarBloqueo, CancellationToken cancellationToken)
    {
        CicloResumenDto? ciclo;
        ProgramaResumenDto? programa;
        IReadOnlyList<BecaExistente> becas;
        try
        {
            ciclo = await ciclos.ObtenerCicloAsync(cicloId, cancellationToken);
            if (ciclo is null)
                return Error.NoEncontrado("Ciclo.NoEncontrado", "No se encontró el ciclo de postulación.");
            if (!ciclo.Abierto)
                return Error.ReglaDeNegocio("Ciclo.NoAbierto", "El ciclo no está abierto para postulaciones.");

            programa = await programas.ObtenerProgramaAsync(ciclo.ProgramaId, cancellationToken);
            if (programa is null)
                return NoDisponible;

            becas = await historialDeBecas.BecasPorIdentificacionAsync(postulante.Identificacion, cancellationToken);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested
            && (ex is HttpRequestException or TaskCanceledException or TimeoutException))
        {
            return NoDisponible;
        }

        var destino = new DestinoDePostulacion(
            programa.Id,
            ciclo.PeriodoAcademico,
            programa.Cobertura,
            programa.PermiteAcumulacion,
            ciclo.PeriodoAcademicoId);

        var evaluacion = PoliticaDobleBeneficio.Evaluar(becas, destino);
        if (evaluacion.ReglaBloqueo != ReglaDobleBeneficio.B && ciclo.PeriodoAcademicoId is null
            && becas.Any(b => b.PeriodoAcademicoId is not null && PoliticaDobleBeneficio.EsVigente(b.Estado)))
            return NoDisponible;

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

            return new Error("DobleBeneficio.Bloqueado", evaluacion.MensajeBloqueo!, Detalles:
                new Dictionary<string, string[]>
                {
                    ["regla"] = [evaluacion.ReglaBloqueo!.Value.ToString()],
                    ["periodo"] = [evaluacion.PeriodoBecaCausante!],
                    ["programa"] = [evaluacion.ProgramaBecaCausante!]
                });
        }

        return new VerificacionDobleBeneficioDto(
            true,
            evaluacion.ConAcumulacion,
            evaluacion.BecaCausanteId);
    }
}

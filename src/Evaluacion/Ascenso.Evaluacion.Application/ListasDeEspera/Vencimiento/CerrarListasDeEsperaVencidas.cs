using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Microsoft.Extensions.Logging;

namespace Ascenso.Evaluacion.Application.ListasDeEspera.Vencimiento;

/// <summary>
/// Orquestador del proceso programado de cierre (HU-25 FA-3, RD-110): obtiene los ciclos con lista vencida aún
/// abierta y delega cada cierre en un ejecutor que usa un alcance y una transacción independientes. Un fallo
/// (resultado fallido o excepción) se registra y no impide cerrar los ciclos restantes; al reintentar, los ya
/// cerrados no vuelven a aparecer en la consulta.
/// </summary>
public sealed class CerrarListasDeEsperaVencidas
{
    private readonly IListaDeEsperaRepository _listas;
    private readonly IEjecutorDeCierreDeListaDeEspera _ejecutor;
    private readonly IReloj _reloj;
    private readonly ILogger<CerrarListasDeEsperaVencidas> _logger;

    public CerrarListasDeEsperaVencidas(
        IListaDeEsperaRepository listas,
        IEjecutorDeCierreDeListaDeEspera ejecutor,
        IReloj reloj,
        ILogger<CerrarListasDeEsperaVencidas> logger)
    {
        _listas = listas;
        _ejecutor = ejecutor;
        _reloj = reloj;
        _logger = logger;
    }

    public async Task<ResumenDeCierreDeListasDto> EjecutarAsync(CancellationToken ct = default)
    {
        var hoy = DateOnly.FromDateTime(_reloj.Ahora.UtcDateTime);
        var ciclos = await _listas.ObtenerCiclosConListaVencidaSinCerrar(hoy, ct);

        var cerradas = 0;
        var fallidas = 0;

        foreach (var ciclo in ciclos)
        {
            try
            {
                var resultado = await _ejecutor.EjecutarAsync(ciclo.Valor, ct);
                if (resultado.EsFallo)
                {
                    fallidas++;
                    _logger.LogWarning(
                        "No se pudo cerrar la lista de espera del ciclo {CicloId}: {Codigo}",
                        ciclo.Valor, resultado.Error.Codigo);
                    continue;
                }

                cerradas++;
            }
            catch (Exception ex)
            {
                fallidas++;
                _logger.LogWarning(ex,
                    "No se pudo cerrar la lista de espera del ciclo {CicloId}; se continuará con los demás",
                    ciclo.Valor);
            }
        }

        return new ResumenDeCierreDeListasDto(cerradas, fallidas);
    }
}

using Ascenso.GestionDeBecas.Domain.Seguimiento;
namespace Ascenso.GestionDeBecas.Application.Seguimiento;

public interface IIdentificacionAcademica
{
    Task<string?> Obtener(Guid oferta, Guid programa, CancellationToken ct);
}

public record PoliticaDeConsulta(int Intentos = 3, int IntervaloMinutos = 5);
public sealed class ConsultarReportesDeUniversidades(IFabricaDeProveedores fabrica, PoliticaDeConsulta? politica = null)
{
    public async Task<(RespuestaAcademica Respuesta, TimeSpan? Espera)> Consultar(Guid universidad,
        string documento, string periodo, ConfiguracionAcademica config, int intento, CancellationToken ct)
    {
        if (!config.IntercambioDeDatosHabilitado || !config.ConvenioVigente)
            return (new(EstadoConsulta.Omitida), null);
        if (string.IsNullOrWhiteSpace(documento) || documento == "—" || fabrica.Obtener(universidad) is not { } api)
            return (new(EstadoConsulta.Configuracion), null);
        var r = await api.ObtenerReporte(universidad, documento, periodo, ct);
        var p = politica ?? new();
        return (r, r.Estado == EstadoConsulta.Fallo && intento < p.Intentos ? TimeSpan.FromMinutes(p.IntervaloMinutos) : null);
    }
}

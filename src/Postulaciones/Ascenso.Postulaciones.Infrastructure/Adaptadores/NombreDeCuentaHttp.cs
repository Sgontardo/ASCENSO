using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Application.Postulantes.Consultas;
using Ascenso.Postulaciones.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Postulaciones.Infrastructure.Adaptadores;

public sealed class NombreDeCuentaHttp(HttpClient http, IConfiguration config) : INombreDeCuentaPort
{
    public async Task<Result<NombreDePersonaDto>> Obtener(Guid cuentaId, CancellationToken ct)
    {
        var fallo = Error.ServicioNoDisponible("Perfil.NombreNoDisponible", "No se pudo obtener el nombre de la cuenta.");
        if (!Uri.TryCreate(config["AREA7_AUTORIZACION_URL"], UriKind.Absolute, out var area7))
            return fallo;
        try
        {
            var contacto = await http.GetFromJsonAsync<NombreDePersonaDto>(
                $"{area7.AbsoluteUri.TrimEnd('/')}/internos/usuarios/{cuentaId}/contacto", ct);
            return string.IsNullOrWhiteSpace(contacto?.Nombre) ? fallo : contacto;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException ||
            ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            return fallo;
        }
    }
}

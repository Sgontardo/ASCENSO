using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application.LineaDeTiempo;
using Ascenso.GestionDeBecas.Domain.Comun;
using Microsoft.Extensions.Configuration;

namespace Ascenso.GestionDeBecas.Infrastructure.Mensajeria;

internal sealed class ContextoDePersonalHttp(HttpClient cliente, IConfiguration config) : IContextoDePersonal
{
    public async Task<Result<ContextoPersonal>> Obtener(Guid usuario, string rol, CancellationToken ct)
    {
        var fallo = new Error("Transitorio.Autorizacion", "No se pudo verificar la autorización.");
        if (!Uri.TryCreate(config["AREA7_AUTORIZACION_URL"], UriKind.Absolute, out var raiz) ||
            raiz.Scheme is not ("http" or "https")) return fallo;
        try
        {
            var roles = rol.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            if (roles.Length == 0) return Error.AccesoDenegado;
            var query = string.Join("&", roles.Select(r => $"roles={Uri.EscapeDataString(r)}"));
            var url = $"{raiz.ToString().TrimEnd('/')}/internos/autorizacion/contexto/{usuario}?{query}";
            using var respuesta = await cliente.GetAsync(url, ct);
            if (respuesta.StatusCode == System.Net.HttpStatusCode.Forbidden) return Error.AccesoDenegado;
            if (!respuesta.IsSuccessStatusCode) return fallo;
            var contexto = await respuesta.Content.ReadFromJsonAsync<ContextoPersonal>(ct);
            if (contexto == null || contexto.UsuarioId != usuario) return fallo;
            return contexto;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException or IOException)
        { return fallo; }
    }
}

internal sealed class ReporteriaDeBecasHttp(HttpClient cliente, IConfiguration config) : IReporteriaDeBecas
{
    // Propuesta D8. El contrato de lectura excluye los datos y textos libres de auditoría.
    private record Respuesta(Guid BecaId, bool? Completa, Registro?[]? Registros);
    private record Registro(Guid? RegistroId, Guid? EventoId, Guid? BecaId, string? Accion, string? Tipo,
        DateTimeOffset OcurridoEn, string? Periodo, Guid? ActorUsuarioId, string? ActorRol);

    public async Task<FuenteExterna> Leer(Guid beca, CancellationToken ct)
    {
        var parcial = new FuenteExterna([], true);
        if (!Uri.TryCreate(config["GESTION_BECAS_D8_URL"], UriKind.Absolute, out var raiz) ||
            raiz.Scheme is not ("http" or "https")) return parcial;
        try
        {
            using var solicitud = new HttpRequestMessage(HttpMethod.Get,
                $"{raiz.ToString().TrimEnd('/')}/internos/becas/{beca}/linea-de-tiempo");
            solicitud.Headers.Authorization = await CredencialesDeServicio.ObtenerAsync(cliente, config, "GESTION_BECAS_D8", ct);
            using var respuesta = await cliente.SendAsync(solicitud, ct);
            if (respuesta.StatusCode != System.Net.HttpStatusCode.OK) return parcial;
            var pagina = await respuesta.Content.ReadFromJsonAsync<Respuesta>(ct);
            if (pagina?.BecaId != beca || pagina.Registros == null) return parcial;
            var incompleta = pagina.Completa != true;
            var hechos = new List<Hecho>();
            foreach (var registro in pagina.Registros)
            {
                var tipo = registro?.Accion ?? registro?.Tipo;
                if (registro == null || registro.BecaId is Guid otro && otro != beca ||
                    (registro.RegistroId ?? registro.EventoId) is not Guid id || id == Guid.Empty ||
                    registro.OcurridoEn == default || string.IsNullOrWhiteSpace(tipo))
                {
                    incompleta = true;
                    continue;
                }
                hechos.Add(new(id, beca, tipo, registro.OcurridoEn, registro.Periodo,
                    registro.ActorUsuarioId, registro.ActorRol));
            }
            return new(hechos.ToArray(), incompleta);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested &&
            ex is HttpRequestException or OperationCanceledException or JsonException or NotSupportedException or IOException or UriFormatException)
        { return parcial; }
    }
}

using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
namespace Ascenso.GestionDeBecas.Infrastructure.Universidades;

public sealed class FabricaDeProveedoresAcademicos(IHttpClientFactory clientes, IConfiguration config) : IFabricaDeProveedores
{
    public IProveedorEstatusAcademico? Obtener(Guid universidad)
    {
        foreach (var clave in new[] { "A", "B" })
        {
            var s = config.GetSection("GESTION_BECAS_UNIVERSIDADES:" + clave);
            if (!Guid.TryParse(s["ID"], out var id) || id != universidad) continue;
            var desarrollo = string.Equals(config["ASPNETCORE_ENVIRONMENT"], "Development", StringComparison.OrdinalIgnoreCase);
            if (!Uri.TryCreate(s["URL"], UriKind.Absolute, out var url) || url.UserInfo.Length != 0 ||
                (url.Scheme != Uri.UriSchemeHttps && !(desarrollo && url.Scheme == Uri.UriSchemeHttp)) ||
                string.IsNullOrWhiteSpace(s["TOKEN"])) return null;
            var http = clientes.CreateClient("Academico");
            http.BaseAddress = url;
            return clave == "A" ? new ProveedorUniversidadA(http, s["TOKEN"]!) : new ProveedorUniversidadB(http, s["TOKEN"]!);
        }
        return null;
    }
}

public sealed class ProveedorUniversidadA(HttpClient http, string token) : ProveedorAcademico(http, token, true);
public sealed class ProveedorUniversidadB(HttpClient http, string token) : ProveedorAcademico(http, token, false);

public abstract class ProveedorAcademico(HttpClient http, string token, bool a) : IProveedorEstatusAcademico
{
    private const int LimiteBytes = 64 * 1024;
    private const string Exceso = "Respuesta omitida por superar 64 KiB.";
    internal static string ParaRevision(string? texto) =>
        texto != null && Encoding.UTF8.GetByteCount(texto) > LimiteBytes ? Exceso : texto ?? "";

    public Task<RespuestaAcademica> ObtenerMatriculaVigente(Guid universidad, string identificacion, string periodo, CancellationToken ct)
        => ObtenerReporte(universidad, identificacion, periodo, ct);

    public async Task<RespuestaAcademica> ObtenerReporte(Guid universidad, string identificacion, string periodo, CancellationToken ct)
    {
        string? texto = null;
        try
        {
            using var peticion = new HttpRequestMessage(HttpMethod.Post, http.BaseAddress);
            peticion.Headers.Authorization = new("Bearer", token);
            peticion.Content = a ? JsonContent.Create(new { identificacion, periodo }) : JsonContent.Create(new { student = new { document = identificacion }, periodo });
            // Con ResponseHeadersRead el timeout de HttpClient termina al recibir las cabeceras.
            using var plazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
            plazo.CancelAfter(http.Timeout);
            using var respuesta = await http.SendAsync(peticion, HttpCompletionOption.ResponseHeadersRead, plazo.Token);
            if ((int)respuesta.StatusCode == 404) return new(EstadoConsulta.Desconocido);
            if ((int)respuesta.StatusCode is 401 or 403) return new(EstadoConsulta.Configuracion);
            if (!respuesta.IsSuccessStatusCode) return new(EstadoConsulta.Fallo);
            if (respuesta.Content.Headers.ContentLength > LimiteBytes)
                return new(EstadoConsulta.Invalida, null, Exceso);
            await using var flujo = await respuesta.Content.ReadAsStreamAsync(plazo.Token);
            // Un byte adicional detecta excesos incluso sin Content-Length.
            var bytes = new byte[LimiteBytes + 1];
            var leidos = await flujo.ReadAtLeastAsync(bytes, bytes.Length, false, plazo.Token);
            if (leidos > LimiteBytes) return new(EstadoConsulta.Invalida, null, Exceso);
            texto = ParaRevision(Encoding.UTF8.GetString(bytes, 0, leidos).TrimStart('\uFEFF'));
            using var json = JsonDocument.Parse(texto);
            var r = json.RootElement;
            var doc = a ? r.GetProperty("identificacion") : r.GetProperty("student").GetProperty("document");
            if (doc.GetString() != identificacion || r.GetProperty("universidadId").GetGuid() != universidad ||
                r.GetProperty("periodo").GetString() != periodo) return new(EstadoConsulta.Invalida, null, texto);
            var estado = a ? r.GetProperty("estadoMatricula").GetString() : r.GetProperty("enrollment").GetProperty("status").GetString() switch
            {
                "active" => "Inscrito",
                "inactive" => "NoInscrito",
                "withdrawn" => "Retirado",
                _ => null
            };
            if (estado == "Retirado" && !r.TryGetProperty(a ? "promedio" : "academic", out _)) return new(EstadoConsulta.Retiro);
            var nota = a ? r.GetProperty("promedio") : r.GetProperty("academic").GetProperty("average");
            var materias = a ? r : r.GetProperty("subjects");
            var valores = r.TryGetProperty("valores", out var v) ? v.Deserialize<Dictionary<string, string>>() : new();
            var datos = new DatosAcademicos(nota.GetDecimal(), materias.GetProperty(a ? "aprobadas" : "passed").GetInt32(),
                materias.GetProperty(a ? "reprobadas" : "failed").GetInt32(), estado, valores!);
            var e = new EstatusAcademicoNormalizado(new(r.GetProperty("version").GetInt64(), datos, a ? 10 : 20, r.GetProperty("referencia").GetString()!));
            return e.Valido ? new(EstadoConsulta.Certificada, e, texto) : new(EstadoConsulta.Invalida, null, texto);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or OperationCanceledException or IOException)
        { return new(EstadoConsulta.Fallo); }
        catch (Exception ex) when (ex is JsonException or FormatException or InvalidOperationException or KeyNotFoundException)
        { return new(EstadoConsulta.Invalida, null, texto); }
    }
}

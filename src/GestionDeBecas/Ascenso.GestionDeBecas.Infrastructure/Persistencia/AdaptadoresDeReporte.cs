using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using System.Net.Http.Json;
using System.Text.Json;
namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

internal sealed class ConfiguracionAcademicaHttp(HttpClient http, IConfiguration config) : IConfiguracionDelPrograma
{
    internal static ConfiguracionAcademica? Leer(JsonElement json)
    {
        var c = json.Deserialize<ConfiguracionAcademica>(new JsonSerializerOptions(JsonSerializerDefaults.Web));
        // D5: una pausa sin máximo válido no debe bloquear reportes ni renovaciones.
        if (c != null && json.TryGetProperty("duracionMaximaDePausaEnDias", out var dias) &&
            dias.ValueKind == JsonValueKind.Number && dias.TryGetInt32(out var maximo) && maximo > 0)
            c = c with { DuracionMaximaDePausaEnDias = maximo };
        if (c?.Condiciones != null && json.TryGetProperty("condiciones", out var condiciones) &&
            condiciones.ValueKind == JsonValueKind.Array)
        {
            int indice = 0;
            foreach (var item in condiciones.EnumerateArray())
            {
                var regla = c.Condiciones[indice];
                if (regla == null) return null;
                var nombreCampo = Texto(item, "campoAcademico");
                var consecuencia = Texto(item, "consecuencia");
                c.Condiciones[indice++] = regla with
                {
                    CampoAcademico = nombreCampo switch
                    {
                        "MateriasReprobadas" => "Reprobadas",
                        "MateriasAprobadas" => "Aprobadas",
                        "Promedio" or "Aprobadas" or "Reprobadas" or "Valores" or null => nombreCampo,
                        _ => "Desconocido"
                    },
                    Consecuencia = Enum.TryParse<Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia>(
                        consecuencia, out var v) && Enum.GetName(v) == consecuencia ? v : null
                };
            }
        }
        static string? Texto(JsonElement item, string campo) => item.TryGetProperty(campo, out var valor)
            && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;
        if (c == null || !json.TryGetProperty("consecuenciaPorReporteNoEntregado", out var campo) ||
            campo.ValueKind != JsonValueKind.String) return c;
        var nombre = campo.GetString();
        return c with { ConsecuenciaPorReporteNoEntregado = Enum.TryParse<Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia>(
            nombre, out var valor) && Enum.GetName(valor) == nombre ? valor : null };
    }

    public async Task<Result<ConfiguracionAcademica>> Obtener(Guid programa, Guid universidad, CancellationToken ct)
    {
        var fallo = new Error("Seguimiento.Dependencia", "Configuración académica no disponible.");
        if (!Uri.TryCreate(config["AREA3_PROGRAMAS_URL"], UriKind.Absolute, out var url)) return fallo;
        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, new Uri(url, $"/internos/programas/{programa}/universidades/{universidad}/configuracion-academica"));
            req.Headers.Authorization = await CredencialesDeServicio.ObtenerAsync(http, config, "GESTION_BECAS_CONFIGURACION_ACADEMICA", ct);
            using var respuesta = await http.SendAsync(req, ct);
            if (!respuesta.IsSuccessStatusCode) return fallo;
            var c = Leer(await respuesta.Content.ReadFromJsonAsync<JsonElement>(ct));
            if (c?.Condiciones == null || c.EscalaMaxima <= c.EscalaMinima || c.CoordinadorId == Guid.Empty ||
                c.Condiciones.Any(x => x == null || string.IsNullOrWhiteSpace(x.Nombre) || x.TipoDeDato is < 1 or > 4) ||
                c.Condiciones.DistinctBy(x => x.Nombre).Count() != c.Condiciones.Length) return fallo;
            return c;
        }
        catch (Exception ex) when (!ct.IsCancellationRequested && ex is HttpRequestException or JsonException or TaskCanceledException) { return fallo; }
    }
}

internal sealed class ClienteFirebaseAlmacen(IConfiguration config) : IDisposable
{
    private readonly object puerta = new();
    private StorageClient? cliente;

    public StorageClient Obtener()
    {
        lock (puerta)
        {
            if (cliente is not null) return cliente;
            var ruta = config["FIREBASE_CREDENTIALS_PATH"];
            if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta))
                throw new IOException("Credenciales de Firebase no configuradas o inaccesibles.");
            cliente = StorageClient.Create(GoogleCredential.FromFile(ruta));
            return cliente;
        }
    }

    public void Dispose()
    {
        lock (puerta)
        {
            cliente?.Dispose();
            cliente = null;
        }
    }
}

internal sealed class AlmacenDeArchivos(
    IConfiguration config,
    ILogger<AlmacenDeArchivos> log,
    ClienteFirebaseAlmacen? firebase = null) : IAlmacenDeArchivos, Application.Pausas.ILectorDeJustificante
{
    readonly List<string> cargas = [];
    readonly string? bucket = config["FIREBASE_STORAGE_BUCKET"];
    readonly string carpeta = string.IsNullOrWhiteSpace(config["GESTION_BECAS_REPORTES_CARPETA_LOCAL"])
        ? Path.Combine(AppContext.BaseDirectory, "reportes-locales") : config["GESTION_BECAS_REPORTES_CARPETA_LOCAL"]!;

    private StorageClient ObtenerClienteFirebase() =>
        firebase is not null
            ? firebase.Obtener()
            : StorageClient.Create(GoogleCredential.FromFile(config["FIREBASE_CREDENTIALS_PATH"]));

    public async Task<Result<Constancia>> Leer(string ruta, CancellationToken ct)
    {
        var error = new Error("Seguimiento.Dependencia", "No se pudo recuperar el justificante.");
        var extension = Path.GetExtension(ruta);
        var mime = extension switch { ".pdf" => "application/pdf", ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg", _ => null };
        if (mime == null || !ruta.StartsWith("becas/", StringComparison.Ordinal) ||
            ruta.Contains("..") || ruta.Contains('\\')) return error;
        try
        {
            using var contenido = new MemoryStream();
            if (string.IsNullOrWhiteSpace(bucket))
            {
                if (config["ASPNETCORE_ENVIRONMENT"] != "Development") return error;
                await using var archivo = File.OpenRead(Path.Combine(carpeta, ruta));
                await archivo.CopyToAsync(contenido, ct);
            }
            else
            {
                await ObtenerClienteFirebase().DownloadObjectAsync(bucket, ruta, contenido, cancellationToken: ct);
            }
            return new Constancia("justificante", "justificante" + extension, mime, contenido.ToArray());
        }
        catch (Exception) when (!ct.IsCancellationRequested) { return error; }
    }
    public async Task Subir(string ruta, Constancia archivo, CancellationToken ct)
    {
        try
        {
            if (string.IsNullOrWhiteSpace(bucket))
            {
                if (config["ASPNETCORE_ENVIRONMENT"] != "Development" || string.IsNullOrWhiteSpace(carpeta))
                    throw new IOException("Almacén no configurado.");
                var destino = Path.Combine(carpeta, ruta);
                Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
                await using var salida = new FileStream(destino, FileMode.CreateNew, FileAccess.Write);
                cargas.Add(ruta);
                await salida.WriteAsync(archivo.Bytes, ct);
            }
            else
            {
                using var stream = new MemoryStream(archivo.Bytes);
                cargas.Add(ruta);
                await ObtenerClienteFirebase().UploadObjectAsync(bucket, ruta, archivo.Mime, stream, cancellationToken: ct);
            }
        }
        catch (Exception ex) when (!ct.IsCancellationRequested) { throw new IOException("No se pudo guardar la constancia.", ex); }
    }
    public async Task Compensar()
    {
        foreach (var ruta in cargas)
        {
            try
            {
                if (!string.IsNullOrWhiteSpace(bucket)) await ObtenerClienteFirebase().DeleteObjectAsync(bucket, ruta);
                else File.Delete(Path.Combine(carpeta, ruta));
            }
            catch (Exception ex) { log.LogWarning(ex, "No se pudo compensar una constancia."); }
        }
        cargas.Clear();
    }
    public void Confirmadas() => cargas.Clear();
}

using Google.Cloud.Storage.V1;
using Google.Apis.Auth.OAuth2;
using System.Collections.Concurrent;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
namespace Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;

// Serializa la inicialización y solo conserva resultados exitosos.
internal sealed class InicializacionReintentable<T>(Func<T> crear) where T : class
{
    private readonly object puerta = new();
    private T? valor;
    public T Value { get { lock (puerta) return valor ??= crear(); } }
    public bool IsValueCreated { get { lock (puerta) return valor is not null; } }
}

public sealed class AlmacenDeArchivosFirebase : IAlmacenDeArchivos, IDisposable
{
    readonly IConfiguration config;
    readonly InicializacionReintentable<GoogleCredential> credencial;
    readonly InicializacionReintentable<StorageClient> cliente;
    readonly InicializacionReintentable<UrlSigner> firmador;

    public AlmacenDeArchivosFirebase(IConfiguration config)
    {
        this.config = config;
        credencial = new(() =>
        {
            var ruta = this.config["FIREBASE_CREDENTIALS_PATH"];
            if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta))
                throw new HttpRequestException("Credenciales de Firebase no configuradas o inaccesibles.");
            try { return GoogleCredential.FromFile(ruta); }
            catch (Exception e) { throw new HttpRequestException("Credenciales de Firebase inválidas.", e); }
        });
        cliente = new(() => StorageClient.Create(credencial.Value));
        firmador = new(() =>
        {
            try { return UrlSigner.FromCredential(credencial.Value); }
            catch (Exception e) when (e is not HttpRequestException)
            { throw new HttpRequestException("No se pudo inicializar el firmador de Firebase.", e); }
        });
    }

    string Bucket => config["FIREBASE_STORAGE_BUCKET"] is { Length: > 0 } b
        ? b
        : throw new HttpRequestException("FIREBASE_STORAGE_BUCKET no configurado.");

    public async Task Guardar(string ruta, byte[] datos, CancellationToken ct)
    {
        try
        {
            using var stream = new MemoryStream(datos);
            await cliente.Value.UploadObjectAsync(Bucket, ruta,
                ruta.EndsWith(".pdf") ? "application/pdf" : "text/csv", stream, cancellationToken: ct);
        }
        catch (Google.GoogleApiException e) { throw new HttpRequestException("Error al guardar archivo en Firebase.", e); }
    }

    public async Task<string> Enlace(string ruta, TimeSpan vigencia, CancellationToken ct)
    {
        try { return await firmador.Value.SignAsync(Bucket, ruta, vigencia, HttpMethod.Get, cancellationToken: ct); }
        catch (Google.GoogleApiException e) { throw new HttpRequestException("Error al firmar enlace en Firebase.", e); }
    }

    public async Task Eliminar(string ruta, CancellationToken ct)
    {
        try { await cliente.Value.DeleteObjectAsync(Bucket, ruta, cancellationToken: ct); }
        catch (Google.GoogleApiException e) when (e.HttpStatusCode == System.Net.HttpStatusCode.NotFound) { }
        catch (Google.GoogleApiException e) { throw new HttpRequestException("Error al eliminar archivo en Firebase.", e); }
    }

    public void Dispose()
    {
        if (cliente.IsValueCreated) cliente.Value.Dispose();
    }
}

public sealed class AlmacenSimulado : IAlmacenDeArchivos
{
    readonly ConcurrentDictionary<string, byte[]> archivos = new();
    public Task Guardar(string ruta, byte[] datos, CancellationToken ct)
    {
        archivos[ruta] = datos;
        return Task.CompletedTask;
    }
    public Task<string> Enlace(string ruta, TimeSpan vigencia, CancellationToken ct) =>
        archivos.TryGetValue(ruta, out var datos)
            ? Task.FromResult("data:" + (ruta.EndsWith(".pdf") ? "application/pdf" : "text/csv") + ";base64," + Convert.ToBase64String(datos))
            : throw new HttpRequestException("Archivo no disponible en el almacén simulado.");
    public Task Eliminar(string ruta, CancellationToken ct)
    {
        archivos.TryRemove(ruta, out _);
        return Task.CompletedTask;
    }
}

using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Application.Documentos;
using Ascenso.Postulaciones.Domain.Postulaciones;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using ObjetoDeStorage = Google.Apis.Storage.v1.Data.Object;

namespace Ascenso.Postulaciones.Infrastructure.Adaptadores;

internal sealed class AlmacenFirebase : IAlmacenDeArchivos
{
    private readonly string _bucket;
    private readonly Lazy<(StorageClient Cliente, UrlSigner Firmador)> _cliente;

    public AlmacenFirebase(string bucket, string credenciales)
    {
        _bucket = bucket;
        _cliente = new Lazy<(StorageClient, UrlSigner)>(() =>
        {
            var cuenta = GoogleCredential.FromFile(credenciales);
            return (StorageClient.Create(cuenta), UrlSigner.FromCredential(cuenta));
        });
    }

    public async Task GuardarAsync(string ruta, ArchivoValidado archivo, Stream contenido, CancellationToken ct)
    {
        var metadatos = new ObjetoDeStorage
        {
            Bucket = _bucket, Name = ruta, ContentType = archivo.TipoMime, CacheControl = "private, no-store",
            ContentDisposition = new ContentDispositionHeaderValue("attachment") { FileNameStar = archivo.NombreOriginal }.ToString()
        };
        try
        {
            using var plazo = CancellationTokenSource.CreateLinkedTokenSource(ct);
            plazo.CancelAfter(TimeSpan.FromMinutes(2));
            await _cliente.Value.Cliente.UploadObjectAsync(metadatos, contenido,
                new UploadObjectOptions { IfGenerationMatch = 0 }, plazo.Token);
        }
        catch (Exception ex) when (EsFallaDeAlmacen(ex, ct))
        {
            throw new AlmacenDeArchivosNoDisponible(ex);
        }
    }

    public async Task<EnlaceDeDocumento> FirmarDescargaAsync(string ruta, DateTimeOffset venceEn, CancellationToken ct)
    {
        try
        {
            var url = await _cliente.Value.Firmador.SignAsync(_bucket, ruta,
                GestionDeDocumentos.VigenciaDeEnlace, HttpMethod.Get, SigningVersion.V4, ct);
            return new EnlaceDeDocumento(url, venceEn);
        }
        catch (Exception ex) when (EsFallaDeAlmacen(ex, ct))
        {
            throw new AlmacenDeArchivosNoDisponible(ex);
        }
    }

    public async Task EliminarAsync(string ruta, CancellationToken ct)
    {
        try
        {
            await _cliente.Value.Cliente.DeleteObjectAsync(_bucket, ruta, cancellationToken: ct);
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            // El objeto puede haber sido limpiado en una ejecución previa.
        }
        catch (Exception ex) when (EsFallaDeAlmacen(ex, ct))
        {
            throw new AlmacenDeArchivosNoDisponible(ex);
        }
    }

    private static bool EsFallaDeAlmacen(Exception ex, CancellationToken ct) => !ct.IsCancellationRequested
        && ex is (GoogleApiException or HttpRequestException or IOException or UnauthorizedAccessException
            or ArgumentException or InvalidOperationException or TimeoutException or TaskCanceledException
            or System.Security.Cryptography.CryptographicException or Newtonsoft.Json.JsonException
            or Google.Apis.Auth.OAuth2.Responses.TokenResponseException);
}

internal sealed class AlmacenSinConfiguracion : IAlmacenDeArchivos
{
    public Task GuardarAsync(string ruta, ArchivoValidado archivo, Stream contenido, CancellationToken ct) =>
        throw new AlmacenDeArchivosNoDisponible();
    public Task<EnlaceDeDocumento> FirmarDescargaAsync(string ruta, DateTimeOffset venceEn, CancellationToken ct) =>
        throw new AlmacenDeArchivosNoDisponible();
    public Task EliminarAsync(string ruta, CancellationToken ct) => throw new AlmacenDeArchivosNoDisponible();
}

public sealed class AlmacenEnMemoria(IReloj reloj) : IAlmacenDeArchivos
{
    private readonly ConcurrentDictionary<string, ArchivoEnMemoria> _archivos = new();
    private readonly ConcurrentDictionary<string, (string Ruta, DateTimeOffset Vence)> _enlaces = new();

    public async Task GuardarAsync(string ruta, ArchivoValidado archivo, Stream contenido, CancellationToken ct)
    {
        using var copia = new MemoryStream();
        await contenido.CopyToAsync(copia, ct);
        if (!_archivos.TryAdd(ruta, new ArchivoEnMemoria(copia.ToArray(), archivo)))
            throw new AlmacenDeArchivosNoDisponible();
    }

    public Task<EnlaceDeDocumento> FirmarDescargaAsync(string ruta, DateTimeOffset venceEn, CancellationToken ct)
    {
        if (!_archivos.ContainsKey(ruta)) throw new AlmacenDeArchivosNoDisponible();
        foreach (var (clave, valor) in _enlaces)
            if (valor.Vence <= reloj.AhoraUtc) _enlaces.TryRemove(clave, out _);
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        _enlaces[token] = (ruta, venceEn);
        return Task.FromResult(new EnlaceDeDocumento($"/descargas-documentales/{token}", venceEn));
    }

    public ArchivoEnMemoria? Descargar(string token) =>
        _enlaces.TryGetValue(token, out var enlace) && enlace.Vence > reloj.AhoraUtc
            && _archivos.TryGetValue(enlace.Ruta, out var archivo) ? archivo : null;

    public Task EliminarAsync(string ruta, CancellationToken ct)
    {
        _archivos.TryRemove(ruta, out _);
        return Task.CompletedTask;
    }

    public sealed record ArchivoEnMemoria(byte[] Contenido, ArchivoValidado Metadatos);
}

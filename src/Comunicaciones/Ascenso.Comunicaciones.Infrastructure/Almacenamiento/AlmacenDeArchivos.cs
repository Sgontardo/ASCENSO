using System.Collections.Concurrent;
using System.Net;
using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Google;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Comunicaciones.Infrastructure.Almacenamiento;

/// <summary>Inicialización perezosa que solo conserva resultados exitosos (reintenta si falló una vez).</summary>
internal sealed class InicializacionReintentable<T>(Func<T> crear) where T : class
{
    private readonly object _puerta = new();
    private T? _valor;

    public T Value
    {
        get
        {
            lock (_puerta) return _valor ??= crear();
        }
    }

    public bool IsValueCreated
    {
        get
        {
            lock (_puerta) return _valor is not null;
        }
    }
}

/// <summary>
/// Firebase Storage (<c>Google.Cloud.Storage.V1</c>): <c>FIREBASE_STORAGE_BUCKET</c> y <c>FIREBASE_CREDENTIALS_PATH</c>.
/// Cualquier error de configuración, credenciales o red se responde como <c>Integracion.AlmacenDeArchivosNoDisponible</c>.
/// </summary>
public sealed class AlmacenDeArchivosFirebase : IAlmacenDeArchivos, IDisposable
{
    private readonly IConfiguration _configuracion;
    private readonly InicializacionReintentable<GoogleCredential> _credencial;
    private readonly InicializacionReintentable<StorageClient> _cliente;

    public AlmacenDeArchivosFirebase(IConfiguration configuracion)
    {
        _configuracion = configuracion;
        _credencial = new InicializacionReintentable<GoogleCredential>(() =>
        {
            var ruta = _configuracion["FIREBASE_CREDENTIALS_PATH"];
            if (string.IsNullOrWhiteSpace(ruta) || !File.Exists(ruta))
                throw new HttpRequestException("Credenciales de Firebase no configuradas o inaccesibles.");
            try
            {
                return GoogleCredential.FromFile(ruta);
            }
            catch (Exception ex)
            {
                throw new HttpRequestException("Credenciales de Firebase inválidas.", ex);
            }
        });
        _cliente = new InicializacionReintentable<StorageClient>(() => StorageClient.Create(_credencial.Value));
    }

    private string Bucket => _configuracion["FIREBASE_STORAGE_BUCKET"] is { Length: > 0 } bucket
        ? bucket
        : throw new HttpRequestException("FIREBASE_STORAGE_BUCKET no configurado.");

    public async Task<Result> GuardarAsync(string ruta, byte[] contenido, string tipoDeContenido, CancellationToken ct = default)
    {
        try
        {
            using var flujo = new MemoryStream(contenido, writable: false);
            await _cliente.Value.UploadObjectAsync(Bucket, ruta, tipoDeContenido, flujo, cancellationToken: ct);
            return Result.Exito();
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return Result.Fallo(AlmacenDeArchivosErrors.NoDisponible);
        }
    }

    public async Task<Result<byte[]?>> LeerAsync(string ruta, CancellationToken ct = default)
    {
        try
        {
            using var flujo = new MemoryStream();
            await _cliente.Value.DownloadObjectAsync(Bucket, ruta, flujo, cancellationToken: ct);
            return Result.Exito<byte[]?>(flujo.ToArray());
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return Result.Exito<byte[]?>(null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return Result.Fallo<byte[]?>(AlmacenDeArchivosErrors.NoDisponible);
        }
    }

    public async Task<Result> EliminarAsync(string ruta, CancellationToken ct = default)
    {
        try
        {
            await _cliente.Value.DeleteObjectAsync(Bucket, ruta, cancellationToken: ct);
            return Result.Exito();
        }
        catch (GoogleApiException ex) when (ex.HttpStatusCode == HttpStatusCode.NotFound)
        {
            return Result.Exito();
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return Result.Fallo(AlmacenDeArchivosErrors.NoDisponible);
        }
    }

    public void Dispose()
    {
        if (_cliente.IsValueCreated) _cliente.Value.Dispose();
    }
}

/// <summary>Solo Development (<c>AlmacenDeArchivos:UsarSimulado</c>): almacén en memoria del proceso.</summary>
public sealed class AlmacenDeArchivosEnMemoria : IAlmacenDeArchivos
{
    private readonly ConcurrentDictionary<string, byte[]> _archivos = new(StringComparer.Ordinal);

    public Task<Result> GuardarAsync(string ruta, byte[] contenido, string tipoDeContenido, CancellationToken ct = default)
    {
        _archivos[ruta] = contenido.ToArray();
        return Task.FromResult(Result.Exito());
    }

    public Task<Result<byte[]?>> LeerAsync(string ruta, CancellationToken ct = default) =>
        Task.FromResult(Result.Exito<byte[]?>(_archivos.TryGetValue(ruta, out var contenido) ? contenido.ToArray() : null));

    public Task<Result> EliminarAsync(string ruta, CancellationToken ct = default)
    {
        _archivos.TryRemove(ruta, out _);
        return Task.FromResult(Result.Exito());
    }
}

/// <summary>Fail-closed: sin simulación y sin configuración completa de Firebase Storage nunca guarda ni lee.</summary>
public sealed class AlmacenDeArchivosNoDisponible : IAlmacenDeArchivos
{
    public Task<Result> GuardarAsync(string ruta, byte[] contenido, string tipoDeContenido, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo(AlmacenDeArchivosErrors.NoDisponible));

    public Task<Result<byte[]?>> LeerAsync(string ruta, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<byte[]?>(AlmacenDeArchivosErrors.NoDisponible));

    public Task<Result> EliminarAsync(string ruta, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo(AlmacenDeArchivosErrors.NoDisponible));
}

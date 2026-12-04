using System.Collections.Concurrent;
using System.Security.Cryptography;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using Google.Apis.Auth.OAuth2;
using Google.Cloud.Storage.V1;
using Microsoft.Extensions.Logging;

namespace Ascenso.Programas.Infrastructure.Adapters;

/// <summary>
/// Almacén de documentos en Firebase Storage (RN-13, CA-30.5). Bucket y credenciales salen de
/// <c>FIREBASE_STORAGE_BUCKET</c> y <c>FIREBASE_CREDENTIALS_PATH</c>; nunca del código. Sin prueba automática:
/// se verifica a mano con un proyecto de prueba (design HU-30, decisión 3).
/// </summary>
public sealed class AlmacenFirebase : IAlmacenDeDocumentos
{
    public const string ClaveBucket = "FIREBASE_STORAGE_BUCKET";
    public const string ClaveCredenciales = "FIREBASE_CREDENTIALS_PATH";

    private readonly StorageClient _cliente;
    private readonly string _bucket;

    public AlmacenFirebase(string bucket, string rutaDeCredenciales)
    {
        _bucket = bucket;
        _cliente = StorageClient.Create(GoogleCredential.FromFile(rutaDeCredenciales));
    }

    public async Task<ReferenciaDeArchivo> GuardarAsync(byte[] contenido, string nombre, string tipoMime, CancellationToken ct = default)
    {
        using var flujo = new MemoryStream(contenido);
        await _cliente.UploadObjectAsync(_bucket, nombre, tipoMime, flujo, cancellationToken: ct);
        return ReferenciaDeArchivo.Crear(nombre, tipoMime, contenido.LongLength).Valor;
    }

    public async Task<byte[]?> LeerAsync(string ruta, CancellationToken ct = default)
    {
        using var flujo = new MemoryStream();
        try
        {
            await _cliente.DownloadObjectAsync(_bucket, ruta, flujo, cancellationToken: ct);
            return flujo.ToArray();
        }
        catch (Google.GoogleApiException error) when (error.HttpStatusCode == System.Net.HttpStatusCode.NotFound)
        {
            return null;
        }
    }

    public Task EliminarAsync(string ruta, CancellationToken ct = default)
        => _cliente.DeleteObjectAsync(_bucket, ruta, cancellationToken: ct);
}

/// <summary>Almacén de desarrollo y pruebas: guarda los documentos en una carpeta local (nunca en Production).</summary>
public sealed class AlmacenLocalSimulado : IAlmacenDeDocumentos
{
    private readonly string _carpeta;

    public AlmacenLocalSimulado(string carpeta) => _carpeta = Path.GetFullPath(carpeta);

    public async Task<ReferenciaDeArchivo> GuardarAsync(byte[] contenido, string nombre, string tipoMime, CancellationToken ct = default)
    {
        var destino = RutaSegura(nombre);
        Directory.CreateDirectory(Path.GetDirectoryName(destino)!);
        await File.WriteAllBytesAsync(destino, contenido, ct);
        return ReferenciaDeArchivo.Crear(nombre, tipoMime, contenido.LongLength).Valor;
    }

    public Task EliminarAsync(string ruta, CancellationToken ct = default)
    {
        var destino = RutaSegura(ruta);
        if (File.Exists(destino)) File.Delete(destino);
        return Task.CompletedTask;
    }

    public async Task<byte[]?> LeerAsync(string ruta, CancellationToken ct = default)
    {
        try
        {
            return await File.ReadAllBytesAsync(RutaSegura(ruta), ct);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    private string RutaSegura(string nombre)
    {
        var destino = Path.GetFullPath(Path.Combine(_carpeta, nombre));
        if (!destino.StartsWith(_carpeta + Path.DirectorySeparatorChar, StringComparison.Ordinal))
            throw new InvalidOperationException("La ruta del documento queda fuera de la carpeta del almacén.");
        return destino;
    }
}

/// <summary>
/// OTP simulado de desarrollo (mismo contrato que la HU-41 del Área 4): código de 6 dígitos ligado al actor, al
/// propósito y a la huella de la operación; vigencia de 5 minutos, 3 intentos y uso único. En desarrollo escribe el
/// código en el log para poder probar. Se reemplaza por la API de Identidad (Área 7) cuando exista.
/// </summary>
public sealed class ServicioOtpSimulado : IServicioOtp
{
    public static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(5);
    public const int IntentosMaximos = 3;

    private sealed class Pendiente
    {
        public required string Codigo { get; init; }
        public required DateTimeOffset VenceEn { get; init; }
        public int Fallidos { get; set; }
        public bool Usado { get; set; }
    }

    private readonly ConcurrentDictionary<(Guid, string, string), Pendiente> _pendientes = new();
    private readonly IReloj _reloj;
    private readonly ILogger<ServicioOtpSimulado> _logger;

    public ServicioOtpSimulado(IReloj reloj, ILogger<ServicioOtpSimulado> logger)
    {
        _reloj = reloj;
        _logger = logger;
    }

    public Task<Result<EmisionDeOtp>> EmitirAsync(Guid actorId, string proposito, string huella, CancellationToken ct = default)
    {
        var codigo = RandomNumberGenerator.GetInt32(0, 1_000_000).ToString("D6");
        var vence = _reloj.Ahora.Add(Vigencia);
        _pendientes[(actorId, proposito, huella)] = new Pendiente { Codigo = codigo, VenceEn = vence };
        _logger.LogInformation("[OTP simulado, solo desarrollo] Código {Codigo} para {Proposito} (vence {VenceEn:O})", codigo, proposito, vence);
        return Task.FromResult(Result.Success(new EmisionDeOtp(vence)));
    }

    public Task<Result<ComprobanteOtp>> ValidarAsync(Guid actorId, string proposito, string huella, string codigo, CancellationToken ct = default)
    {
        if (!_pendientes.TryGetValue((actorId, proposito, huella), out var pendiente))
            return Fallo(OtpErrors.NoSolicitado);

        lock (pendiente)
        {
            if (pendiente.Usado) return Fallo(OtpErrors.YaUsado);
            if (pendiente.Fallidos >= IntentosMaximos) return Fallo(OtpErrors.IntentosAgotados);
            if (_reloj.Ahora > pendiente.VenceEn) return Fallo(OtpErrors.Vencido);

            if (!CryptographicOperations.FixedTimeEquals(
                    System.Text.Encoding.ASCII.GetBytes(pendiente.Codigo), System.Text.Encoding.ASCII.GetBytes(codigo ?? string.Empty)))
            {
                pendiente.Fallidos++;
                return Fallo(pendiente.Fallidos >= IntentosMaximos ? OtpErrors.IntentosAgotados : OtpErrors.Incorrecto);
            }

            pendiente.Usado = true;
            return Task.FromResult(Result.Success(ComprobanteOtp.Crear(proposito, huella, _reloj.Ahora)));
        }
    }

    /// <summary>Solo para pruebas: el código pendiente de una operación.</summary>
    internal string? CodigoPendiente(Guid actorId, string proposito, string huella)
        => _pendientes.TryGetValue((actorId, proposito, huella), out var p) ? p.Codigo : null;

    private static Task<Result<ComprobanteOtp>> Fallo(Error error) => Task.FromResult(Result.Failure<ComprobanteOtp>(error));
}

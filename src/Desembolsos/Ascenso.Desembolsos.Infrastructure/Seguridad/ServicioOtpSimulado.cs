using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Microsoft.Extensions.Logging;

namespace Ascenso.Desembolsos.Infrastructure.Seguridad;

/// <summary>Estado del OTP simulado. Singleton: sobrevive entre peticiones. SOLO Development y pruebas.</summary>
public sealed class AlmacenDeOtpSimulado
{
    internal sealed class Entrada
    {
        public required string Codigo { get; init; }
        public required DateTimeOffset VenceEn { get; init; }
        public int Intentos { get; set; }
        public bool Usado { get; set; }
    }

    internal readonly ConcurrentDictionary<(Guid Actor, string Operacion, string Huella), Entrada> Entradas = new();

    /// <summary>Para pruebas y desarrolladores (en el simulado no hay envío real de correo).</summary>
    public string? CodigoPendiente(Guid actorId, string operacion, string huella) =>
        Entradas.TryGetValue((actorId, operacion, huella), out var e) && !e.Usado ? e.Codigo : null;
}

public sealed class ServicioOtpSimulado : IServicioOtp
{
    public const int Digitos = 6;
    public const int IntentosMaximos = 3;
    public static readonly TimeSpan Vigencia = TimeSpan.FromMinutes(5);

    private readonly AlmacenDeOtpSimulado _almacen;
    private readonly IReloj _reloj;
    private readonly ILogger<ServicioOtpSimulado> _log;

    public ServicioOtpSimulado(AlmacenDeOtpSimulado almacen, IReloj reloj, ILogger<ServicioOtpSimulado> log)
    {
        _almacen = almacen;
        _reloj = reloj;
        _log = log;
    }

    public Task<Result<EmisionDeOtp>> EmitirAsync(
        Guid actorId, string proposito, string huella, CancellationToken ct)
    {
        var ahora = _reloj.Ahora;

        foreach (var (k, e) in _almacen.Entradas)
        {
            if (e.VenceEn < ahora.AddHours(-1))
                _almacen.Entradas.TryRemove(k, out _);
        }

        var entrada = new AlmacenDeOtpSimulado.Entrada
        {
            Codigo = RandomNumberGenerator.GetInt32(0, (int)Math.Pow(10, Digitos)).ToString($"D{Digitos}"),
            VenceEn = ahora + Vigencia
        };
        _almacen.Entradas[(actorId, proposito, huella)] = entrada;

        // Solo en el simulado: permite probar manualmente sin correo ni Identidad.
        _log.LogWarning("OTP SIMULADO para el actor {ActorId}: {Codigo}", actorId, entrada.Codigo);

        return Task.FromResult(Result.Exito(new EmisionDeOtp(entrada.VenceEn)));
    }

    public Task<Result<ComprobanteOtp>> ValidarAsync(
        Guid actorId, string proposito, string huella, string codigo, CancellationToken ct)
    {
        if (!_almacen.Entradas.TryGetValue((actorId, proposito, huella), out var entrada))
            return Fallo(OtpErrors.NoSolicitado());

        lock (entrada)
        {
            if (entrada.Usado)
                return Fallo(OtpErrors.YaUsado());
            if (entrada.Intentos >= IntentosMaximos)
                return Fallo(OtpErrors.IntentosAgotados());

            var ahora = _reloj.Ahora;
            if (ahora >= entrada.VenceEn)
            {
                entrada.Intentos = IntentosMaximos;
                return Fallo(OtpErrors.Vencido());
            }

            var coincide = CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(entrada.Codigo),
                Encoding.UTF8.GetBytes(codigo ?? string.Empty));

            if (!coincide)
            {
                entrada.Intentos++;
                return Fallo(entrada.Intentos >= IntentosMaximos
                    ? OtpErrors.IntentosAgotados()
                    : OtpErrors.Incorrecto(IntentosMaximos - entrada.Intentos));
            }

            entrada.Usado = true;
            return Task.FromResult(Result.Exito(new ComprobanteOtp(proposito, actorId, huella, ahora)));
        }
    }

    private static Task<Result<ComprobanteOtp>> Fallo(Error e) => Task.FromResult(Result.Fallo<ComprobanteOtp>(e));
}

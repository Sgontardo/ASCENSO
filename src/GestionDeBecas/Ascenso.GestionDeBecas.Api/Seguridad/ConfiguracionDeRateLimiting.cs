using System.Globalization;
using System.Threading.RateLimiting;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Microsoft.AspNetCore.RateLimiting;

namespace Ascenso.GestionDeBecas.Api.Seguridad;

public static class ConfiguracionDeRateLimiting
{
    public const string Solicitud = "OtpSolicitud";

    private sealed class LimiteDeValidaciones(IHttpContextAccessor contexto, bool activo, int limite, TimeSpan ventana)
        : ILimiteDeValidacionesOtp, IDisposable
    {
        private readonly PartitionedRateLimiter<Guid> porActor = PartitionedRateLimiter.Create<Guid, Guid>(actor =>
            RateLimitPartition.GetFixedWindowLimiter(actor, _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = limite,
                Window = ventana,
                QueueLimit = 0
            }));

        public bool Excedido(Guid actor)
        {
            if (!activo) return false;
            using var intento = porActor.AttemptAcquire(actor);
            if (intento.IsAcquired) return false;
            if (contexto.HttpContext is { } http) IndicarEspera(http, intento);
            return true;
        }

        public void Dispose() => porActor.Dispose();
    }

    private static void IndicarEspera(HttpContext http, RateLimitLease intento)
    {
        if (intento.TryGetMetadata(MetadataName.RetryAfter, out var espera))
            http.Response.Headers.RetryAfter = Math.Ceiling(espera.TotalSeconds).ToString(CultureInfo.InvariantCulture);
    }

    public static void AgregarLimitesOtp(this IServiceCollection servicios, IConfiguration config)
    {
        const string prefijo = "GESTION_BECAS_OTP_RATE_LIMIT_";
        var activo = config.GetValue<bool?>(prefijo + "HABILITADO") ?? true;
        int Leer(string clave, int defecto)
        {
            var valor = config.GetValue<int?>(prefijo + clave) ?? defecto;
            return valor > 0 ? valor : throw new InvalidOperationException($"{prefijo}{clave} debe ser positivo.");
        }

        var ventana = TimeSpan.FromSeconds(Leer("VENTANA_SEGUNDOS", 300));
        var solicitudes = Leer("SOLICITUDES", 5);
        var confirmaciones = Leer("CONFIRMACIONES", 10);

        servicios.AddHttpContextAccessor();
        servicios.AddSingleton<ILimiteDeValidacionesOtp>(sp => new LimiteDeValidaciones(
            sp.GetRequiredService<IHttpContextAccessor>(), activo, confirmaciones, ventana));

        servicios.AddRateLimiter(opciones =>
        {
            opciones.AddPolicy(Solicitud, contexto =>
            {
                if (!activo)
                    return RateLimitPartition.GetNoLimiter(Solicitud);

                var sujeto = contexto.User.FindFirst("sub")?.Value
                    ?? contexto.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var clave = Solicitud + ":" + (Guid.TryParse(sujeto, out var id) ? id.ToString() : sujeto);
                return RateLimitPartition.GetFixedWindowLimiter(clave, _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = solicitudes,
                    Window = ventana,
                    QueueLimit = 0
                });
            });

            opciones.OnRejected = async (rechazo, ct) =>
            {
                IndicarEspera(rechazo.HttpContext, rechazo.Lease);

                var error = OtpErrors.DemasiadasSolicitudes();
                await Results.Problem(title: error.Codigo, detail: error.Mensaje, statusCode: 429)
                    .ExecuteAsync(rechazo.HttpContext);
            };
        });
    }
}

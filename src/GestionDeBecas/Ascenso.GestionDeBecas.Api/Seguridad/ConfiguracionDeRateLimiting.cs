using System.Globalization;
using System.Threading.RateLimiting;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Microsoft.AspNetCore.RateLimiting;

namespace Ascenso.GestionDeBecas.Api.Seguridad;

public static class ConfiguracionDeRateLimiting
{
    public const string Solicitud = "OtpSolicitud";
    public const string Confirmacion = "OtpConfirmacion";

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

        servicios.AddRateLimiter(opciones =>
        {
            void Politica(string nombre, int limite) =>
                opciones.AddPolicy(nombre, contexto =>
                {
                    if (!activo)
                        return RateLimitPartition.GetNoLimiter(nombre);

                    var sujeto = contexto.User.FindFirst("sub")?.Value
                        ?? contexto.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                    var clave = nombre + ":" + (Guid.TryParse(sujeto, out var id) ? id.ToString() : sujeto);
                    return RateLimitPartition.GetFixedWindowLimiter(clave, _ => new FixedWindowRateLimiterOptions
                    {
                        PermitLimit = limite,
                        Window = ventana,
                        QueueLimit = 0
                    });
                });

            Politica(Solicitud, solicitudes);
            Politica(Confirmacion, confirmaciones);
            opciones.OnRejected = async (rechazo, ct) =>
            {
                if (rechazo.Lease.TryGetMetadata(MetadataName.RetryAfter, out var espera))
                    rechazo.HttpContext.Response.Headers.RetryAfter =
                        Math.Ceiling(espera.TotalSeconds).ToString(CultureInfo.InvariantCulture);

                var error = OtpErrors.DemasiadasSolicitudes();
                await Results.Problem(title: error.Codigo, detail: error.Mensaje, statusCode: 429)
                    .ExecuteAsync(rechazo.HttpContext);
            };
        });
    }
}

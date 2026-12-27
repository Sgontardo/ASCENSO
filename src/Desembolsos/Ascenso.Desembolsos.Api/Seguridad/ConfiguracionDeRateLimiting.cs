using System.Globalization;
using System.Threading.RateLimiting;
using Ascenso.Desembolsos.Application.Abstracciones;
using Microsoft.AspNetCore.RateLimiting;

namespace Ascenso.Desembolsos.Api.Seguridad;

public static class ConfiguracionDeRateLimiting
{
    public const string Solicitud = "OtpSolicitud";
    public const string Confirmacion = "OtpConfirmacion";

    public static void AgregarLimitesOtp(this IServiceCollection servicios, IConfiguration config, bool esDesarrollo = true)
    {
        const string prefijo = "DESEMBOLSOS_OTP_RATE_LIMIT_";
        var activo = Ascenso.Desembolsos.Infrastructure.Integracion.ConfiguracionSegura.LeerBooleano(config, prefijo + "HABILITADO", porDefecto: true);
        if (!activo && !esDesarrollo)
            throw new InvalidOperationException($"{prefijo}HABILITADO no puede desactivarse fuera de Development.");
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

                    var sujeto = contexto.User.FindFirst("sub")?.Value;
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

namespace Ascenso.Gateway.Api.Middleware;

/// <summary>
/// Bloquea en el borde, antes de YARP, toda la superficie interna/M2M/OTP que no debe
/// ser accesible desde el portal.
/// </summary>
public sealed class BloqueoSuperficieInternaMiddleware
{
    private static readonly string[] PrefijosBloqueados =
    [
        "/internos",
        "/integracion",
        "/api/postulaciones/internos",
        "/api/postulaciones/integracion",
        "/api/identidad/otp"
    ];

    private readonly RequestDelegate _siguiente;

    public BloqueoSuperficieInternaMiddleware(RequestDelegate siguiente)
    {
        _siguiente = siguiente;
    }

    public async Task InvokeAsync(HttpContext contexto)
    {
        var ruta = contexto.Request.Path.Value ?? string.Empty;
        if (EsRutaBloqueada(ruta))
        {
            contexto.Response.StatusCode = StatusCodes.Status404NotFound;
            return;
        }

        await _siguiente(contexto);
    }

    public static bool EsRutaBloqueada(string ruta)
    {
        if (string.IsNullOrEmpty(ruta))
        {
            return false;
        }

        var normalizada = ruta.Length > 1 ? ruta.TrimEnd('/') : ruta;
        if (normalizada.Length == 0)
        {
            normalizada = "/";
        }

        return PrefijosBloqueados.Any(prefijo =>
            normalizada.Equals(prefijo, StringComparison.OrdinalIgnoreCase) ||
            normalizada.StartsWith(prefijo + "/", StringComparison.OrdinalIgnoreCase));
    }
}

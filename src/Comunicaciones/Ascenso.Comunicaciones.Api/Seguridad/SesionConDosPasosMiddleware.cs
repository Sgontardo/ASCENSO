using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Comunicaciones.Api.Seguridad;

/// <summary>
/// Sesión con dos pasos (HU-74, RN-12, RD-23): una sesión del personal sin el segundo factor no opera en ningún endpoint
/// protegido de este servicio, aunque llame directo al servidor (CA-74.1, CA-74.4). Responde 401 con
/// <c>WWW-Authenticate: Bearer error="insufficient_user_authentication"</c> (RFC 9470) para que el portal lleve a la
/// persona a la verificación. Los endpoints anónimos y los tokens de postulantes, becarios y servicios no cambian.
/// </summary>
public sealed class SesionConDosPasosMiddleware
{
    /// <summary>Roles que exigen el segundo factor: los del personal y la marca compuesta del realm.</summary>
    public static readonly string[] RolesConSegundoFactor =
    {
        "RequiereSegundoFactor", "Coordinador", "MiembroDelComite", "AdministradorFinanciero", "Direccion", "PersonalInterno"
    };

    public const string CodigoDeError = "Sesion.SegundoFactorRequerido";

    private readonly RequestDelegate _siguiente;

    public SesionConDosPasosMiddleware(RequestDelegate siguiente) => _siguiente = siguiente;

    public async Task InvokeAsync(HttpContext contexto)
    {
        var endpoint = contexto.GetEndpoint();
        var protegido = endpoint?.Metadata.GetMetadata<IAuthorizeData>() is not null && endpoint.Metadata.GetMetadata<IAllowAnonymous>() is null;
        var usuario = contexto.User;
        if (!protegido || usuario.Identity?.IsAuthenticated != true || !RolesConSegundoFactor.Any(usuario.IsInRole)
            || ConfiguracionDeSeguridad.TieneSegundoFactor(usuario))
        {
            await _siguiente(contexto);
            return;
        }

        contexto.Response.StatusCode = StatusCodes.Status401Unauthorized;
        contexto.Response.Headers.WWWAuthenticate =
            "Bearer error=\"insufficient_user_authentication\", error_description=\"Se requiere la verificacion en dos pasos.\"";
        await contexto.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = StatusCodes.Status401Unauthorized,
            Title = CodigoDeError,
            Detail = "Complete la verificación en dos pasos para continuar."
        }, options: null, contentType: "application/problem+json");
    }
}

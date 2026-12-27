using Ascenso.Gateway.Api.Middleware;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Yarp.ReverseProxy.Transforms;

var builder = WebApplication.CreateBuilder(args);

const string PoliticaCorsPortalWeb = "PortalWeb";
var origenesCors = LeerOrigenesCors(builder.Configuration);

builder.Services.AddCors(opciones =>
{
    opciones.AddPolicy(PoliticaCorsPortalWeb, politica =>
    {
        politica
            .WithOrigins(origenesCors)
            .AllowAnyMethod()
            .WithHeaders(
                "Authorization",
                "Content-Type",
                "X-Correlation-Id",
                "X-Requested-With",
                "X-SignalR-User-Agent")
            .WithExposedHeaders("Content-Disposition", "X-Correlation-Id")
            .AllowCredentials();
    });
});

builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddTransforms(builderContext =>
    {
        builderContext.AddResponseTransform(async transformContext =>
        {
            if (transformContext.ProxyResponse is null)
            {
                return;
            }

            var headers = transformContext.HttpContext.Response.Headers;
            var corsHeaders = headers.Keys
                .Where(clave => clave.StartsWith("Access-Control-", StringComparison.OrdinalIgnoreCase))
                .ToArray();
            foreach (var clave in corsHeaders)
            {
                headers.Remove(clave);
            }

            var proveedores = transformContext.HttpContext.RequestServices;
            var policyProvider = proveedores.GetRequiredService<ICorsPolicyProvider>();
            var corsService = proveedores.GetRequiredService<ICorsService>();
            var politica = await policyProvider.GetPolicyAsync(transformContext.HttpContext, PoliticaCorsPortalWeb);
            if (politica is not null)
            {
                var resultado = corsService.EvaluatePolicy(transformContext.HttpContext, politica);
                corsService.ApplyResult(resultado, transformContext.HttpContext.Response);
            }
        });
    });

var app = builder.Build();

app.UseMiddleware<CorrelacionMiddleware>();
app.UseCors(PoliticaCorsPortalWeb);
app.UseMiddleware<BloqueoSuperficieInternaMiddleware>();

app.MapGet("/salud", () => Results.Ok(new
{
    estado = "Saludable",
    servicio = "Ascenso.Gateway.Api",
    clusters = new[]
    {
        "postulaciones",
        "evaluacion",
        "programas",
        "desembolsos",
        "gestion-de-becas",
        "comunicaciones",
        "reporteria",
        "administracion"
    }
}));

app.MapReverseProxy();

app.Run();

static string[] LeerOrigenesCors(IConfiguration configuracion)
{
    var valor = configuracion["GATEWAY_CORS_ORIGENES"];
    if (string.IsNullOrWhiteSpace(valor))
    {
        valor = configuracion["CORS_ORIGENES_PERMITIDOS"];
    }

    var origenes = (valor ?? string.Empty)
        .Split([',', ';'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Where(origen => !string.IsNullOrWhiteSpace(origen))
        .Distinct(StringComparer.OrdinalIgnoreCase)
        .ToArray();

    return origenes.Length > 0 ? origenes : ["http://localhost:3000"];
}

public partial class Program;

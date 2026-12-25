using Ascenso.Gateway.Api.Middleware;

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
            .AllowCredentials();
    });
});

builder.Services
    .AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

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

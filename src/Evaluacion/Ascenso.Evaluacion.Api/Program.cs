// Raíz de composición del microservicio Ascenso.Evaluacion (Área 2 — Evaluación y Comité).
using System.Text.Json.Serialization;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application;
using Ascenso.Evaluacion.Infrastructure;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// CORS para el frontend del portal (Flujo 1 del Área 2): en desarrollo local, src/Web (:3000) consume
// directamente este microservicio (:5002) sin API Gateway. Los orígenes se parametrizan por configuración
// (Cors:OrigenesPermitidos) o por CORS_ORIGENES_PERMITIDOS; en Development el valor por defecto es el portal.
const string PoliticaCorsDelPortal = "FrontendDelPortal";
var origenesConfigurados = builder.Configuration.GetSection("Cors:OrigenesPermitidos").Get<string[]>()
                           ?? Array.Empty<string>();
var origenesDelEntorno = (builder.Configuration["CORS_ORIGENES_PERMITIDOS"] ?? string.Empty)
    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
var origenesPermitidos = origenesConfigurados
    .Concat(origenesDelEntorno)
    .Where(origen => !string.IsNullOrWhiteSpace(origen))
    .Select(origen => origen.Trim())
    .Distinct(StringComparer.OrdinalIgnoreCase)
    .ToArray();
if (origenesPermitidos.Length == 0 && builder.Environment.IsDevelopment())
    origenesPermitidos = new[] { "http://localhost:3000" };

builder.Services.AddCors(opciones =>
{
    if (origenesPermitidos.Length == 0) return;
    opciones.AddPolicy(PoliticaCorsDelPortal, politica => politica
        .WithOrigins(origenesPermitidos)
        .AllowAnyMethod()
        .WithHeaders("Authorization", "Content-Type", "X-Correlation-Id")
        .WithExposedHeaders("X-Correlation-Id"));
});

// El directorio simulado de evaluadores solo se admite en desarrollo (D-A2-08).
if (!builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Keycloak:UsarDirectorioSimulado"))
    throw new InvalidOperationException("Keycloak:UsarDirectorioSimulado solo puede usarse en el entorno Development.");
if (!builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("CatalogoDeCiclos:UsarSimulado"))
    throw new InvalidOperationException("CatalogoDeCiclos:UsarSimulado solo puede usarse en el entorno Development.");
if (!builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("CatalogoDePostulaciones:UsarSimulado"))
    throw new InvalidOperationException("CatalogoDePostulaciones:UsarSimulado solo puede usarse en el entorno Development.");
if (!builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("ConsultaDeExpediente:UsarSimulada"))
    throw new InvalidOperationException("ConsultaDeExpediente:UsarSimulada solo puede usarse en el entorno Development.");
if (!builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("CondicionesDelPrograma:UsarSimulado"))
    throw new InvalidOperationException("CondicionesDelPrograma:UsarSimulado solo puede usarse en el entorno Development.");
if (!builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("ConflictosDelCoordinador:UsarSimulado"))
    throw new InvalidOperationException("ConflictosDelCoordinador:UsarSimulado solo puede usarse en el entorno Development.");
if (!builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("Autorizacion:UsarSimulado"))
    throw new InvalidOperationException("Autorizacion:UsarSimulado solo puede usarse en el entorno Development.");

builder.Services
    .AddControllers()
    .AddJsonOptions(json => json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();

builder.Services.AgregarAplicacion();
builder.Services.AgregarInfraestructura(builder.Configuration);
builder.Services.AgregarSeguridad(builder.Configuration);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(swagger =>
{
    swagger.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ASCENSO — Evaluación y Comité",
        Version = "v1",
        Description = "Microservicio del Área 2: comité evaluador, rúbrica, evaluación, ranking y lista de espera."
    });
    var esquema = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT emitido por Keycloak (Coordinador con verificación en dos pasos).",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
    };
    swagger.AddSecurityDefinition("Bearer", esquema);
    swagger.AddSecurityRequirement(new OpenApiSecurityRequirement { [esquema] = Array.Empty<string>() });
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();

    if (app.Configuration.GetValue<bool>("Evaluacion:AplicarMigracionesAlIniciar"))
    {
        await using var alcance = app.Services.CreateAsyncScope();
        await alcance.ServiceProvider.GetRequiredService<EvaluacionDbContext>().Database.MigrateAsync();
    }
}

app.UseExceptionHandler();
if (origenesPermitidos.Length > 0)
    app.UseCors(PoliticaCorsDelPortal);
app.UseAuthentication();
app.UseMiddleware<ContextoDeUsuarioMiddleware>();
app.UseAuthorization();
app.MapControllers();

// Salud del servicio para el compose y el gateway (plan de microservicios criterio 9); sin autenticación.
app.MapGet("/salud", () => Results.Ok(new { estado = "ok", servicio = "Ascenso.Evaluacion" }))
    .AllowAnonymous()
    .ExcludeFromDescription();

app.Run();

/// <summary>Expuesta para las pruebas de integración con WebApplicationFactory.</summary>
public partial class Program { }

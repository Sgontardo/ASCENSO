// Raíz de composición del microservicio Ascenso.Comunicaciones (Área 6 — Comunicaciones).
using System.Text.Json.Serialization;
using Ascenso.Comunicaciones.Api.Seguridad;
using Ascenso.Comunicaciones.Application;
using Ascenso.Comunicaciones.Infrastructure;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// CORS para el portal (src/Web, :3000). Orígenes por Cors:OrigenesPermitidos o CORS_ORIGENES_PERMITIDOS.
const string PoliticaCorsDelPortal = "FrontendDelPortal";
var origenesPermitidos = (builder.Configuration.GetSection("Cors:OrigenesPermitidos").Get<string[]>() ?? Array.Empty<string>())
    .Concat((builder.Configuration["CORS_ORIGENES_PERMITIDOS"] ?? string.Empty)
        .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
    .Where(origen => !string.IsNullOrWhiteSpace(origen))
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
        Title = "ASCENSO — Comunicaciones",
        Version = "v1",
        Description = "Microservicio del Área 6: notificaciones, recordatorios, consultas y tiempo real."
    });
    var esquema = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        In = ParameterLocation.Header,
        Description = "JWT emitido por Keycloak.",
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

    if (app.Configuration.GetValue<bool>("Comunicaciones:AplicarMigracionesAlIniciar"))
    {
        await using var alcance = app.Services.CreateAsyncScope();
        await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>().Database.MigrateAsync();
    }
}

app.UseExceptionHandler();
if (origenesPermitidos.Length > 0)
    app.UseCors(PoliticaCorsDelPortal);
app.UseAuthentication();
app.UseMiddleware<ContextoDeUsuarioMiddleware>();
app.UseAuthorization();
app.MapControllers();

// Salud del servicio para el compose y el gateway; sin autenticación.
app.MapGet("/salud", () => Results.Ok(new { estado = "ok", servicio = "Ascenso.Comunicaciones" }))
    .AllowAnonymous()
    .ExcludeFromDescription();

app.Run();

/// <summary>Expuesta para las pruebas de integración con WebApplicationFactory.</summary>
public partial class Program { }

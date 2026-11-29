// Raíz de composición del microservicio Ascenso.Evaluacion (Área 2 — Evaluación y Comité).
using System.Text.Json.Serialization;
using Ascenso.Evaluacion.Api.Seguridad;
using Ascenso.Evaluacion.Application;
using Ascenso.Evaluacion.Infrastructure;
using Ascenso.Evaluacion.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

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

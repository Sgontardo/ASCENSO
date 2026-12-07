// Raíz de composición del microservicio Ascenso.Administracion (Área 7 — Identidad y Acceso + Calendario Académico).
using System.Text.Json.Serialization;
using Ascenso.Administracion.Api.Seguridad;
using Ascenso.Administracion.Application;
using Ascenso.Administracion.Application.Verificacion;
using Ascenso.Administracion.Infrastructure;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Infrastructure.Verificacion;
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

// Los adaptadores simulados solo se admiten en desarrollo (misma regla que el Área 2). Cada HU agrega aquí su clave.
string[] clavesSimuladas = ["UsoDePeriodo:UsarSimulado", "DirectorioDePersonal:UsarSimulado", "DirectorioDeCuentas:UsarSimulado",
    "ProveedorDeIdentidad:UsarSimulado"];
foreach (var claveSimulada in clavesSimuladas)
    if (!builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>(claveSimulada))
        throw new InvalidOperationException($"{claveSimulada} solo puede usarse en el entorno Development.");

builder.Services
    .AddControllers()
    .AddJsonOptions(json => json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();

builder.Services.AgregarAplicacion();
builder.Services.AgregarInfraestructura(builder.Configuration);

// Sin SMTP en desarrollo, el código de verificación se escribe en el log para poder probar a mano. Nunca fuera de él.
if (builder.Environment.IsDevelopment() && string.IsNullOrWhiteSpace(builder.Configuration["SMTP_HOST"]))
    builder.Services.AddSingleton<IEnvioDeCodigo, EnvioDeCodigoEnLog>();
builder.Services.AgregarSeguridad(builder.Configuration);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(swagger =>
{
    swagger.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ASCENSO — Administración",
        Version = "v1",
        Description = "Microservicio del Área 7: identidad y acceso, conflictos de interés y calendario académico."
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

    if (app.Configuration.GetValue<bool>("Administracion:AplicarMigracionesAlIniciar"))
    {
        await using var alcance = app.Services.CreateAsyncScope();
        await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Database.MigrateAsync();
    }
}

app.UseExceptionHandler();
if (origenesPermitidos.Length > 0)
    app.UseCors(PoliticaCorsDelPortal);
app.UseAuthentication();
app.UseMiddleware<SesionConDosPasosMiddleware>(); // HU-74: el personal sin segundo factor no opera
app.UseMiddleware<ContextoDeUsuarioMiddleware>();
app.UseAuthorization();
app.MapControllers();

// Salud del servicio para el compose y el gateway; sin autenticación.
app.MapGet("/salud", () => Results.Ok(new { estado = "ok", servicio = "Ascenso.Administracion" }))
    .AllowAnonymous()
    .ExcludeFromDescription();

app.Run();

/// <summary>Expuesta para las pruebas de integración con WebApplicationFactory.</summary>
public partial class Program { }

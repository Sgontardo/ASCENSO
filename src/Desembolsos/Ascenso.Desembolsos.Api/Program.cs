using System.Text.Json.Serialization;
using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Application;
using Ascenso.Desembolsos.Infrastructure;
using Ascenso.Desembolsos.Infrastructure.Integracion;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
var esDesarrollo = builder.Environment.IsDevelopment();

builder.Services
    .AddControllers()
    .ConfigureApiBehaviorOptions(o => o.SuppressModelStateInvalidFilter = true) // valida ValidacionBehavior
    .AddJsonOptions(json => json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddHealthChecks()
    .AddCheck<VerificacionDeBaseDeDatos>("postgresql");
builder.Services.AddExceptionHandler<ManejadorDeExcepciones>();

builder.Services.AgregarAplicacion();
builder.Services.AgregarInfraestructura(builder.Configuration, esDesarrollo);
builder.Services.AgregarSeguridad(builder.Configuration);

builder.Services.AgregarLimitesOtp(builder.Configuration, esDesarrollo);

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(swagger =>
{
    swagger.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ASCENSO — Desembolsos",
        Version = "v1",
        Description = "Microservicio del Área 4: datos de pago, calendario y desembolsos."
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

    var xmlArchivo = $"{typeof(Program).Assembly.GetName().Name}.xml";
    var xmlRuta = Path.Combine(AppContext.BaseDirectory, xmlArchivo);
    if (File.Exists(xmlRuta))
        swagger.IncludeXmlComments(xmlRuta, includeControllerXmlComments: true);
});

var app = builder.Build();

if (esDesarrollo)
{
    app.Logger.LogWarning("Modo Development: si SEGUIMIENTO_URL falta o SEGUIMIENTO_SIMULADO=true, el estado de la beca está SIMULADO.");
    app.Logger.LogWarning("Modo Development: si IDENTIDAD_URL falta o IDENTIDAD_SIMULADO=true, el OTP de operaciones sensibles está SIMULADO.");
    app.UseSwagger();
    app.UseSwaggerUI();

    if (app.Configuration.LeerBooleano("Desembolsos:AplicarMigracionesAlIniciar"))
    {
        await using var alcance = app.Services.CreateAsyncScope();
        await alcance.ServiceProvider.GetRequiredService<DesembolsosDbContext>().Database.MigrateAsync();
    }
}

app.UseExceptionHandler();
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["X-Frame-Options"] = "DENY";
    ctx.Response.Headers["Referrer-Policy"] = "no-referrer";
    await next();
});
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapHealthChecks("/health").AllowAnonymous();
app.MapControllers();

app.Run();

public partial class Program { }

file sealed class VerificacionDeBaseDeDatos(IServiceScopeFactory scopes) : IHealthCheck
{
    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken ct = default)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<DesembolsosDbContext>();
            if (!await db.Database.CanConnectAsync(ct))
                return HealthCheckResult.Unhealthy("No se pudo conectar a PostgreSQL.");
            var catalogo = scope.ServiceProvider.GetRequiredService<CatalogoBancario>();
            if (!catalogo.EsDesarrollo && !catalogo.TieneReglas &&
                !await db.ReglasDeCuenta.AnyAsync(x => x.Banco.ToLower() != "banco uno", ct))
                return HealthCheckResult.Unhealthy("Faltan reglas bancarias aprobadas.");
            return HealthCheckResult.Healthy("PostgreSQL disponible.");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Error al verificar PostgreSQL.", ex);
        }
    }
}

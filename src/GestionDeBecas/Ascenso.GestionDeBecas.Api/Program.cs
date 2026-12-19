using System.Text.Json.Serialization;
using Ascenso.GestionDeBecas.Api.Comun;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Ascenso.GestionDeBecas.Application;
using Ascenso.GestionDeBecas.Infrastructure;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddGestionDeBecasApplication();
builder.Services.AddGestionDeBecasInfrastructure(builder.Configuration);
builder.Services.AddSeguridadKeycloak(builder.Environment);
builder.Services.AgregarLimitesOtp(builder.Configuration);
ConfiguracionDeSeguridad.ValidarConfiguracionDeIdentidad(builder.Configuration, builder.Environment);
if (builder.Configuration.GetValue<bool>("IDENTIDAD_SIMULADO"))
{
    builder.Services.AddSingleton<Ascenso.GestionDeBecas.Infrastructure.Seguridad.AlmacenDeOtpSimulado>();
    builder.Services.AddScoped<Ascenso.GestionDeBecas.Application.Abstracciones.IServicioOtp,
        Ascenso.GestionDeBecas.Infrastructure.Seguridad.ServicioOtpSimulado>();
}

builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorDeExcepciones>();

builder.Services
    .AddControllers()
    .AddJsonOptions(opts =>
    {
        opts.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(opts =>
{
    // Distintos controladores declaran contratos anidados con el mismo nombre.
    static string NombreEsquema(Type tipo)
    {
        if (tipo.IsArray) return NombreEsquema(tipo.GetElementType()!) + "Array";
        if (tipo.IsGenericType)
            return string.Concat(tipo.GetGenericArguments().Select(NombreEsquema)) + tipo.Name.Split('`')[0];
        return tipo.IsNested ? $"{tipo.DeclaringType!.Name}.{tipo.Name}" : tipo.Name;
    }
    opts.CustomSchemaIds(NombreEsquema);
    opts.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ASCENSO · Gestión de la Beca API (Área 5)",
        Version = "v1",
    });

    var esquemaBearer = new OpenApiSecurityScheme
    {
        Name = "Authorization",
        Description = "Token JWT emitido por Keycloak (Bearer {token})",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
    };

    opts.AddSecurityDefinition("Bearer", esquemaBearer);
    opts.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        [esquemaBearer] = Array.Empty<string>(),
    });
});

var app = builder.Build();

// Nunca EnsureCreated: en Development se aplican las migraciones EF Core si está habilitado.
if (app.Environment.IsDevelopment()
    && bool.TryParse(app.Configuration["GestionDeBecas:AplicarMigracionesAlIniciar"], out var aplicarMigraciones)
    && aplicarMigraciones)
{
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
    await db.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();

app.MapGet("/salud", () => Results.Ok(new
{
    estado = "Saludable",
    servicio = "Ascenso.GestionDeBecas",
})).AllowAnonymous();

app.MapControllers();

app.Run();

/// <summary>Punto de entrada expuesto para WebApplicationFactory en las pruebas de integración.</summary>
public partial class Program;

using System.Text.Json.Serialization;
using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Api.Seguridad;
using Ascenso.Desembolsos.Application;
using Ascenso.Desembolsos.Infrastructure;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);
var esDesarrollo = builder.Environment.IsDevelopment();

builder.Services
    .AddControllers()
    .ConfigureApiBehaviorOptions(o => o.SuppressModelStateInvalidFilter = true) // valida ValidacionBehavior
    .AddJsonOptions(json => json.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddProblemDetails();
builder.Services.AddExceptionHandler<ManejadorDeExcepciones>();

builder.Services.AgregarAplicacion();
builder.Services.AgregarInfraestructura(builder.Configuration, esDesarrollo);
builder.Services.AgregarSeguridad(builder.Configuration);

builder.Services.AgregarLimitesOtp(builder.Configuration);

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

    if (app.Configuration.GetValue<bool>("Desembolsos:AplicarMigracionesAlIniciar"))
    {
        await using var alcance = app.Services.CreateAsyncScope();
        await alcance.ServiceProvider.GetRequiredService<DesembolsosDbContext>().Database.MigrateAsync();
    }
}

app.UseExceptionHandler();
app.UseAuthentication();
app.UseAuthorization();
app.UseRateLimiter();
app.MapControllers();

app.Run();

public partial class Program { }

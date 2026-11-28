using System.Security.Claims;
using Ascenso.Programas.Application.Behaviors;
using Ascenso.Programas.Application.Programas.Registrar;
using Ascenso.Programas.Infrastructure;
using FluentValidation;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi.Models;

var builder = WebApplication.CreateBuilder(args);

// ── Controladores ──────────────────────────────────────────────────────────
builder.Services.AddControllers();

// ── OpenAPI / Swagger (3.3.9) ───────────────────────────────────────────────
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo
    {
        Title = "ASCENSO - API de Programas de Becas",
        Version = "v1",
        Description = "Microservicio para la gestión y registro de programas de becas (HU-26, RF-11)."
    });
});

// ── MediatR y Pipelines (design.md §3.4) ────────────────────────────────────
builder.Services.AddScoped<RegistrarProgramaHandler>();
builder.Services.AddMediatR(cfg =>
{
    cfg.RegisterServicesFromAssembly(typeof(RegistrarProgramaCommand).Assembly);
    cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(AutorizacionBehavior<,>));
    cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(AlcanceDelProgramaBehavior<,>)); // HU-27: alcance del Coordinador
    cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidacionBehavior<,>));
    cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(TransaccionBehavior<,>));
});

// ── FluentValidation ────────────────────────────────────────────────────────
builder.Services.AddValidatorsFromAssemblyContaining<RegistrarProgramaValidator>();

// ── Infraestructura y Persistencia ──────────────────────────────────────────
builder.Services.AddInfrastructure(builder.Configuration);

// HU-27 (tarea 5.2): el usuario actual se lee de los claims del JWT (reemplaza los valores fijos de Infraestructura).
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<Ascenso.Programas.Application.Abstractions.IUsuarioActual, Ascenso.Programas.Api.Seguridad.UsuarioActualDesdeClaims>();

// HU-27 (tarea 4.3): universidades simuladas solo fuera de Production, hasta la HU-30 (D-A2-08).
if (builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment("Testing"))
    builder.Services.AddUniversidadesElegiblesSimuladas();

// ── Autenticación y Autorización (3.3.4, RN-12) ─────────────────────────────
builder.Services.AddAuthentication("TestScheme")
    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>("TestScheme", _ => { });

builder.Services.AddAuthorization(options =>
{
    // Política que exige rol Dirección y verificación en dos pasos (RN-12)
    options.AddPolicy("RequiereDireccion2FA", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(ClaimTypes.Role, "Direccion");
        policy.RequireClaim("2fa", "true");
    });

    // HU-28 (tarea 5.2): personal interno que publica o supervisa ciclos (Coordinador o Dirección) con 2FA.
    options.AddPolicy("RequiereUsuarioInterno2FA", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(ClaimTypes.Role, "Coordinador", "Direccion");
        policy.RequireClaim("2fa", "true");
    });

    // HU-29 (tarea 5.2): donantes, aportes y ajustes; Administrador Financiero o Dirección con 2FA (CA-29.6, RN-12).
    options.AddPolicy("RequiereFinanzasODireccion2FA", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(ClaimTypes.Role, "AdministradorFinanciero", "Direccion");
        policy.RequireClaim("2fa", "true");
    });

    // HU-27 (tarea 5.3): Coordinador de programa con verificación en dos pasos (RN-12).
    // Que sea el responsable del programa lo verifica AlcanceDelProgramaBehavior.
    options.AddPolicy("RequiereCoordinador2FA", policy =>
    {
        policy.RequireAuthenticatedUser();
        policy.RequireClaim(ClaimTypes.Role, "Coordinador");
        policy.RequireClaim("2fa", "true");
    });
});

var app = builder.Build();

// Migraciones de EF Core: se aplican al arrancar solo en desarrollo; nunca EnsureCreated (design decisión 2).
// Fuera de desarrollo se aplican con `dotnet ef database update` o un paso de despliegue.
if (app.Environment.IsDevelopment())
{
    using var scope = app.Services.CreateScope();
    var db = scope.ServiceProvider.GetRequiredService<Ascenso.Programas.Infrastructure.Persistence.BecasDbContext>();
    await db.Database.MigrateAsync();
}

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();

// Clase pública para WebApplicationFactory en tests de integración
public partial class Program { }

/// <summary>
/// Handler de autenticación extensible para entornos locales y pruebas.
/// </summary>
public class TestAuthHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public TestAuthHandler(
        Microsoft.Extensions.Options.IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        System.Text.Encodings.Web.UrlEncoder encoder)
        : base(options, logger, encoder)
    {
    }

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // Si el encabezado X-Test-Role viene en la solicitud (usado para probar permisos)
        var role = Request.Headers["X-Test-Role"].FirstOrDefault() ?? "Direccion";
        var has2Fa = Request.Headers["X-Test-2FA"].FirstOrDefault() ?? "true";

        var claims = new List<Claim>
        {
            // X-Test-UserId fija el usuario (necesario para probar el alcance del Coordinador, CA-27.6)
            new(ClaimTypes.NameIdentifier, Request.Headers["X-Test-UserId"].FirstOrDefault() ?? Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, role),
            new("2fa", has2Fa)
        };

        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, "TestScheme");

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

using System.Security.Claims;
using Becas.Application.Behaviors;
using Becas.Application.Programas.Registrar;
using Becas.Infrastructure;
using FluentValidation;
using MediatR;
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
    cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(ValidacionBehavior<,>));
    cfg.AddBehavior(typeof(IPipelineBehavior<,>), typeof(TransaccionBehavior<,>));
});

// ── FluentValidation ────────────────────────────────────────────────────────
builder.Services.AddValidatorsFromAssemblyContaining<RegistrarProgramaValidator>();

// ── Infraestructura y Persistencia ──────────────────────────────────────────
builder.Services.AddInfrastructure(builder.Configuration);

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
});

var app = builder.Build();

// Asegurar creación de base de datos e índices
using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<Becas.Infrastructure.Persistence.BecasDbContext>();
    db.Database.EnsureCreated();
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
            new(ClaimTypes.NameIdentifier, Guid.NewGuid().ToString()),
            new(ClaimTypes.Role, role),
            new("2fa", has2Fa)
        };

        var identity = new ClaimsIdentity(claims, "TestAuth");
        var principal = new ClaimsPrincipal(identity);
        var ticket = new AuthenticationTicket(principal, "TestScheme");

        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}

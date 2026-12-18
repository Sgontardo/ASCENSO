using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Ascenso.GestionDeBecas.Integration.Tests.Api;

public class ConfiguracionDeSeguridadTests
{
    [Theory]
    [InlineData("amr", "otp", true)]
    [InlineData("amr", "Otp", true)]
    [InlineData("amr", "OTP", true)]
    [InlineData("amr", "pwd", false)]
    [InlineData("otro", "otp", false)]
    [InlineData("http://schemas.microsoft.com/claims/authnmethodsreferences", "OTP", true)]
    public void Reconoce_solo_el_metodo_otp(string tipo, string valor, bool esperado)
    {
        var identidad = new ClaimsIdentity(new[] { new Claim(tipo, valor) }, "Bearer");
        Assert.Equal(esperado, ConfiguracionDeSeguridad.TieneSegundoFactor(new ClaimsPrincipal(identidad)));
    }

    private static IHost Crear(string autoridad, string audiencia)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["KEYCLOAK_AUTHORITY"] = autoridad;
        builder.Configuration["KEYCLOAK_URL"] = "";
        builder.Configuration["KEYCLOAK_AUDIENCIA"] = audiencia;
        builder.Services.AddSeguridadKeycloak(builder.Environment);
        return builder.Build();
    }

    [Theory]
    [InlineData("", "gestion-becas-api")]
    [InlineData("https://id.test", " ; ")]
    public async Task Rechaza_configuracion_incompleta_al_arrancar(string autoridad, string audiencia)
    {
        using var host = Crear(autoridad, audiencia);
        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => host.StartAsync());
        Assert.Contains("Keycloak", error.Message);
    }

    [Fact]
    public async Task Valida_ambas_audiencias()
    {
        using var host = Crear("https://id.test", "gestion-becas-api, seguimiento-api");
        await host.StartAsync();
        var opciones = host.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get("Bearer");
        Assert.True(opciones.TokenValidationParameters.ValidateAudience);
        Assert.Equal(new[] { "gestion-becas-api", "seguimiento-api" }, opciones.TokenValidationParameters.ValidAudiences);
        await host.StopAsync();
    }
}

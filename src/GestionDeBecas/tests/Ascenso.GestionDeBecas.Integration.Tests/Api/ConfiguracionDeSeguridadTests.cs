using System.Security.Claims;
using Ascenso.GestionDeBecas.Api.Seguridad;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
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

    private static IHost Crear(string autoridad, string audiencia, Dictionary<string, string?>? extras = null)
    {
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration["KEYCLOAK_AUTHORITY"] = autoridad;
        builder.Configuration["KEYCLOAK_URL"] = "";
        builder.Configuration["KEYCLOAK_AUDIENCIA"] = audiencia;
        if (extras is not null)
        {
            foreach (var (clave, valor) in extras)
                builder.Configuration[clave] = valor;
        }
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

    [Fact]
    public async Task Gestion_becas_keycloak_issuer_configura_ambos_emisores_validos()
    {
        using var host = Crear(
            "https://keycloak.interno/realms/ascenso/",
            "gestion-becas-api",
            new() { ["GESTION_BECAS_KEYCLOAK_ISSUER"] = "https://auth.ascenso.org/realms/ascenso/" });
        await host.StartAsync();
        var opciones = host.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get("Bearer");
        Assert.Equal("https://keycloak.interno/realms/ascenso", opciones.Authority);
        Assert.Equal(
            new[] { "https://keycloak.interno/realms/ascenso", "https://auth.ascenso.org/realms/ascenso" },
            opciones.TokenValidationParameters.ValidIssuers);
        await host.StopAsync();
    }

    [Fact]
    public async Task Keycloak_issuer_actua_como_respaldo_cuando_falta_el_especifico()
    {
        using var host = Crear(
            "https://keycloak.interno/realms/ascenso",
            "gestion-becas-api",
            new()
            {
                ["GESTION_BECAS_KEYCLOAK_ISSUER"] = "",
                ["KEYCLOAK_ISSUER"] = "https://auth.ascenso.org/realms/ascenso"
            });
        await host.StartAsync();
        var opciones = host.Services.GetRequiredService<IOptionsMonitor<JwtBearerOptions>>().Get("Bearer");
        Assert.Equal(
            new[] { "https://keycloak.interno/realms/ascenso", "https://auth.ascenso.org/realms/ascenso" },
            opciones.TokenValidationParameters.ValidIssuers);
        await host.StopAsync();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ftp://administracion:8080")]
    [InlineData("http://usuario:clave@administracion:8080")]
    public void Fuera_de_development_rechaza_identidad_url_faltante_o_invalida(string? identidadUrl)
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["IDENTIDAD_SIMULADO"] = "false",
                ["IDENTIDAD_URL"] = identidadUrl
            })
            .Build();

        var error = Assert.Throws<InvalidOperationException>(() =>
            ConfiguracionDeSeguridad.ValidarConfiguracionDeIdentidad(config, new AmbienteDePrueba(Environments.Production)));
        Assert.Contains("IDENTIDAD_URL", error.Message);
    }

    [Fact]
    public void Fuera_de_development_acepta_identidad_url_http_valida()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["IDENTIDAD_SIMULADO"] = "false",
                ["IDENTIDAD_URL"] = "https://identidad.ascenso.org"
            })
            .Build();

        ConfiguracionDeSeguridad.ValidarConfiguracionDeIdentidad(config, new AmbienteDePrueba(Environments.Production));
    }

    [Fact]
    public void Fuera_de_development_rechaza_identidad_simulado()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["IDENTIDAD_SIMULADO"] = "true"
            })
            .Build();

        var error = Assert.Throws<InvalidOperationException>(() =>
            ConfiguracionDeSeguridad.ValidarConfiguracionDeIdentidad(config, new AmbienteDePrueba(Environments.Production)));
        Assert.Contains("IDENTIDAD_SIMULADO", error.Message);
    }

    private sealed class AmbienteDePrueba(string nombre) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = nombre;
        public string ApplicationName { get; set; } = "Ascenso.GestionDeBecas.Api";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

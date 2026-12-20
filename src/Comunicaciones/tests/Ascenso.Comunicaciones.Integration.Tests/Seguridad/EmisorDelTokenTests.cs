using Ascenso.Comunicaciones.Api.Seguridad;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace Ascenso.Comunicaciones.Integration.Tests.Seguridad;

/// <summary>
/// En Compose el servicio consulta Keycloak por la red interna (http://keycloak:8080) pero el portal obtiene el
/// token con el emisor público (http://localhost:8080): ambos emisores deben aceptarse.
/// </summary>
public class EmisorDelTokenTests
{
    private const string EmisorInterno = "http://keycloak:8080/realms/ascenso";
    private const string EmisorPublico = "http://localhost:8080/realms/ascenso";

    [Fact]
    public void Con_emisor_publico_acepta_el_interno_y_el_publico()
    {
        var opciones = OpcionesDelJwt(new()
        {
            ["COMUNICACIONES_KEYCLOAK_ISSUER"] = EmisorPublico + "/",
        });

        opciones.TokenValidationParameters.ValidIssuers.Should().BeEquivalentTo(EmisorInterno, EmisorPublico);
    }

    [Fact]
    public void Acepta_tambien_la_variable_comun_KEYCLOAK_ISSUER()
    {
        var opciones = OpcionesDelJwt(new() { ["KEYCLOAK_ISSUER"] = EmisorPublico });

        opciones.TokenValidationParameters.ValidIssuers.Should().BeEquivalentTo(EmisorInterno, EmisorPublico);
    }

    [Fact]
    public void Deduplica_cuando_el_emisor_publico_coincide_con_el_interno()
    {
        var opciones = OpcionesDelJwt(new() { ["COMUNICACIONES_KEYCLOAK_ISSUER"] = EmisorInterno + "/" });

        opciones.TokenValidationParameters.ValidIssuers.Should().Equal(EmisorInterno);
    }

    [Fact]
    public void Sin_emisor_publico_solo_vale_el_emisor_de_Authority()
    {
        var opciones = OpcionesDelJwt(new());

        opciones.Authority.Should().Be(EmisorInterno);
        opciones.TokenValidationParameters.ValidIssuers.Should().BeNull();
    }

    private static JwtBearerOptions OpcionesDelJwt(Dictionary<string, string?> adicionales)
    {
        var valores = new Dictionary<string, string?>
        {
            ["KEYCLOAK_URL"] = "http://keycloak:8080",
            ["KEYCLOAK_REALM"] = "ascenso",
            ["KEYCLOAK_AUDIENCIA"] = "comunicaciones-api",
        };
        foreach (var (clave, valor) in adicionales) valores[clave] = valor;

        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();
        var servicios = new ServiceCollection().AddLogging();
        servicios.AgregarSeguridad(configuracion);

        return servicios.BuildServiceProvider()
            .GetRequiredService<IOptionsMonitor<JwtBearerOptions>>()
            .Get(JwtBearerDefaults.AuthenticationScheme);
    }
}

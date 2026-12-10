using System.Net;
using Ascenso.Programas.Integration.Tests.Apoyo;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// Despliegue web y emisor público de Keycloak (RF-37): en Compose el navegador obtiene tokens con el emisor
/// público del realm, mientras los clientes de servicio siguen usando el emisor interno. Programas acepta los dos
/// emisores configurados y rechaza cualquier otro.
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiSeguridadEmisorTests
{
    private const string Bandeja = "/api/programas/pendientes-de-aprobacion";
    private readonly BaseDeDatosFixture _bd;

    public ApiSeguridadEmisorTests(BaseDeDatosFixture bd) => _bd = bd;

    private ApiDePrueba Api(bool conEmisorPublico = true) =>
        conEmisorPublico ? new(_bd) : ApiDePrueba.SinEmisorPublico(_bd);

    [Fact]
    public async Task TokenDelNavegadorConEmisorPublico_Responde200()
    {
        using var api = Api();

        var respuesta = await api.ConToken(ApiDePrueba.Token("Direccion", emisor: ApiDePrueba.EmisorPublico)).GetAsync(Bandeja);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TokenDeServicioConEmisorInterno_Responde200()
    {
        using var api = Api();

        var respuesta = await api.ConToken(ApiDePrueba.Token("Direccion", emisor: ApiDePrueba.EmisorInterno)).GetAsync(Bandeja);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TokenDeOtroEmisor_Responde401()
    {
        using var api = Api();

        var respuesta = await api.ConToken(ApiDePrueba.Token("Direccion", emisor: "http://otro-keycloak/realms/ascenso"))
            .GetAsync(Bandeja);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SinEmisorPublicoConfigurado_AceptaSoloElEmisorInterno()
    {
        using var api = Api(conEmisorPublico: false);

        var interno = await api.ConToken(ApiDePrueba.Token("Direccion", emisor: ApiDePrueba.EmisorInterno)).GetAsync(Bandeja);
        var publico = await api.ConToken(ApiDePrueba.Token("Direccion", emisor: ApiDePrueba.EmisorPublico)).GetAsync(Bandeja);

        interno.StatusCode.Should().Be(HttpStatusCode.OK);
        publico.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

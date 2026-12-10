using System.Net;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// Despliegue web y emisor público de Keycloak (RF-37): en Compose el navegador obtiene tokens con el emisor
/// público del realm, mientras los clientes de servicio siguen usando el emisor interno. Evaluación acepta los
/// dos emisores configurados y rechaza cualquier otro.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class SeguridadEmisorTests : IDisposable
{
    private readonly BaseDeDatosFixture _bd;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();
    private readonly List<ApiDePrueba> _apis = new();

    public SeguridadEmisorTests(BaseDeDatosFixture bd) => _bd = bd;

    public void Dispose()
    {
        foreach (var api in _apis)
            api.Dispose();
    }

    private ApiDePrueba Api(bool conEmisorPublico = true)
    {
        var api = conEmisorPublico ? new(_bd) : ApiDePrueba.SinEmisorPublico(_bd);
        _apis.Add(api);
        return api;
    }

    private string Ruta => $"/api/evaluacion/programas/{_programa.Valor}/comite";

    private string TokenDeCoordinador(string emisor) =>
        ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Coordinador" }, new[] { _programa }, emisor: emisor);

    [Fact]
    public async Task TokenDelNavegadorConEmisorPublico_Responde200()
    {
        var api = Api();

        var respuesta = await api.ConToken(TokenDeCoordinador(ApiDePrueba.EmisorPublico)).GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TokenDeServicioConEmisorInterno_Responde200()
    {
        var api = Api();

        var respuesta = await api.ConToken(TokenDeCoordinador(ApiDePrueba.EmisorInterno)).GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TokenDeOtroEmisor_Responde401()
    {
        var api = Api();

        var respuesta = await api.ConToken(TokenDeCoordinador("http://otro-keycloak/realms/ascenso")).GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task SinEmisorPublicoConfigurado_AceptaSoloElEmisorInterno()
    {
        var api = Api(conEmisorPublico: false);

        var interno = await api.ConToken(TokenDeCoordinador(ApiDePrueba.EmisorInterno)).GetAsync(Ruta);
        var publico = await api.ConToken(TokenDeCoordinador(ApiDePrueba.EmisorPublico)).GetAsync(Ruta);

        interno.StatusCode.Should().Be(HttpStatusCode.OK);
        publico.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }
}

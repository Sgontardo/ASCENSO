using System.Net;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;

namespace Ascenso.Comunicaciones.Integration.Tests.Seguridad;

/// <summary>
/// RF-32 / RF-29 / RF-37 (Auditoría al 100 %, §3.2): los endpoints de consultas y notificaciones declaran una política
/// por rol. Sin token, 401; con una cuenta de servicio o un rol fuera de la política, 403. La regla de propietario la
/// sigue aplicando el caso de uso (ver <c>ConsultasTests</c>).
/// </summary>
public sealed class PoliticasExplicitasApiTests : IClassFixture<ApiDePrueba>
{
    private const string Consultas = "api/comunicaciones/consultas";
    private const string Notificaciones = "api/comunicaciones/notificaciones";
    private static readonly Guid Id = Guid.NewGuid();

    private readonly ApiDePrueba _api;

    public PoliticasExplicitasApiTests(ApiDePrueba api) => _api = api;

    public static TheoryData<string, string> EndpointsDePersonas() => new()
    {
        { "POST", Consultas },
        { "GET", $"{Consultas}/mias" },
        { "GET", $"{Consultas}/{Id}" },
        { "POST", $"{Consultas}/{Id}/mensajes" },
        { "POST", $"{Consultas}/{Id}/cierre" },
        { "GET", $"{Consultas}/{Id}/mensajes/{Guid.NewGuid()}/adjunto" },
        { "GET", Notificaciones },
        { "POST", $"{Notificaciones}/{Id}/leida" }
    };

    public static TheoryData<string, string> EndpointsDelSolicitante() => new()
    {
        { "POST", Consultas },
        { "GET", $"{Consultas}/mias" },
        { "POST", $"{Consultas}/{Id}/mensajes" }
    };

    [Theory]
    [MemberData(nameof(EndpointsDePersonas))]
    public async Task EndpointDePersonas_SinToken_Responde401(string metodo, string ruta)
    {
        var respuesta = await _api.CreateClient().SendAsync(Solicitud(metodo, ruta));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(EndpointsDePersonas))]
    public async Task EndpointDePersonas_CuentaDeServicio_Responde403(string metodo, string ruta)
    {
        var respuesta = await _api.ClienteDeServicio().SendAsync(Solicitud(metodo, ruta));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [MemberData(nameof(EndpointsDelSolicitante))]
    public async Task EndpointDelSolicitante_RolDePersonal_Responde403(string metodo, string ruta)
    {
        var respuesta = await _api.ClienteDe("Coordinador").SendAsync(Solicitud(metodo, ruta));

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task MisNotificaciones_RolDePersonal_Responde200()
    {
        var respuesta = await _api.ClienteDe("PersonalInterno").GetAsync(Notificaciones);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task MisConsultas_Becario_Responde200()
    {
        var respuesta = await _api.ClienteDe("Becario").GetAsync($"{Consultas}/mias");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
    }

    private static HttpRequestMessage Solicitud(string metodo, string ruta) =>
        new(new HttpMethod(metodo), ruta)
        {
            Content = metodo == "POST" ? new MultipartFormDataContent() : null
        };
}

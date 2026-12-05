using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>
/// Endpoint técnico de salud del microservicio (Docker Compose y API Gateway): anónimo, sin secretos.
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class SaludApiTests : IDisposable
{
    private readonly ApiDePrueba _api;

    public SaludApiTests(BaseDeDatosFixture bd) => _api = new ApiDePrueba(bd);

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task GET_Salud_SinToken_Responde200OkConEstadoYServicio_SinExponerSecretos()
    {
        var respuesta = await _api.CreateClient().GetAsync("/salud");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var cuerpo = await respuesta.Content.ReadFromJsonAsync<JsonElement>();
        cuerpo.GetProperty("estado").GetString().Should().Be("ok");
        cuerpo.GetProperty("servicio").GetString().Should().Be("Ascenso.Evaluacion");
        cuerpo.EnumerateObject().Select(p => p.Name)
            .Should().BeEquivalentTo(new[] { "estado", "servicio" },
                "la salud no debe exponer cadenas de conexión ni secretos");
    }
}

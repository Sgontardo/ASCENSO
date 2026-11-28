using System.Net;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

[Collection(PostgresCollection.Nombre)]
public sealed class SeguridadApiTests : IDisposable
{
    private const string Ruta = "/api/desembolsos/mi-beca/datos-de-pago";
    private readonly ApiDePrueba _api;

    public SeguridadApiTests(PostgresFixture pg) => _api = new ApiDePrueba(pg);

    public void Dispose() => _api.Dispose();

    [Fact]
    public async Task Sin_token_POST_responde_401() =>
        (await _api.CreateClient().PostAsJsonAsync(Ruta, new { })).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Sin_token_GET_responde_401() =>
        (await _api.CreateClient().GetAsync(Ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);

    [Fact]
    public async Task Token_firmado_por_otro_responde_401()
    {
        var falso = ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Becario" }, BecarioId.Nuevo())[..^4] + "AAAA";

        (await _api.ConToken(falso).GetAsync(Ruta)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("Coordinador")]
    [InlineData("MiembroDelComite")]
    public async Task CA_40_4_Coordinador_y_comite_no_pueden_registrar(string rol)
    {
        var token = ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { rol }, BecarioId.Nuevo());

        (await _api.ConToken(token).PostAsJsonAsync(Ruta, new { })).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CA_40_4_Coordinador_no_puede_consultar_datos_de_pago()
    {
        var token = ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Coordinador" }, null);

        (await _api.ConToken(token).GetAsync(Ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Rol_Becario_sin_claim_becarioId_responde_403()
    {
        var token = ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Becario" }, null);

        (await _api.ConToken(token).GetAsync(Ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}

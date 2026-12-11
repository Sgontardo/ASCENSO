using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.IdentityModel.Tokens;

namespace Ascenso.Programas.Integration.Tests.Api;

/// <summary>
/// Cambio técnico, tarea 5.1 (spec "Acceso solo con un JWT válido de Keycloak"): cada endpoint exige un JWT del realm
/// configurado; los encabezados de identidad propios ya no valen.
/// </summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class ApiSeguridadJwtTests : IClassFixture<ApiDePrueba>
{
    private const string Bandeja = "/api/programas/pendientes-de-aprobacion";
    private readonly ApiDePrueba _api;

    public ApiSeguridadJwtTests(ApiDePrueba api) => _api = api;

    private async Task<object> ProgramaValidoAsync() => new
    {
        Nombre = "Beca Jwt " + Guid.NewGuid().ToString()[..8],
        PeriodoInicioId = Guid.NewGuid(),
        Cobertura = new { Tipo = 1 },
        Cupo = 5,
        DuracionPeriodos = 2,
        CoordinadorId = Guid.NewGuid(),
        Aportes = new[] { new { DonanteId = await _api.RegistrarDonanteAsync(), Monto = 1_000m } }
    };

    [Fact]
    public async Task SinToken_401()
    {
        (await _api.CreateClient().GetAsync(Bandeja)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TokenDeOtroEmisor_401()
    {
        var token = ApiDePrueba.Token("Direccion", emisor: "http://otro-keycloak/realms/ascenso");

        (await _api.ConToken(token).GetAsync(Bandeja)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TokenDeLasPantallasConElEmisorPublico_200()
    {
        // En Docker Compose el navegador pide el token por localhost:8080 y los servicios por keycloak:8080:
        // Programas acepta los dos emisores del mismo realm.
        var token = ApiDePrueba.Token("Direccion", emisor: ApiDePrueba.EmisorPublico);

        (await _api.ConToken(token).GetAsync(Bandeja)).StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task TokenFirmadoConOtraClave_401()
    {
        var token = ApiDePrueba.Token("Direccion", clave: new SymmetricSecurityKey(RandomNumberGenerator.GetBytes(32)));

        (await _api.ConToken(token).GetAsync(Bandeja)).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TokenVencido_401YNoRegistra()
    {
        var token = ApiDePrueba.Token("Direccion", expira: DateTime.UtcNow.AddMinutes(-10));

        var r = await _api.ConToken(token).PostAsJsonAsync("/api/programas", await ProgramaValidoAsync());

        r.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task EncabezadoDeIdentidadFalso_401()
    {
        var cliente = _api.CreateClient();
        cliente.DefaultRequestHeaders.Add("X-Test-Role", "Direccion");
        cliente.DefaultRequestHeaders.Add("X-Test-2FA", "true");

        (await cliente.PostAsJsonAsync("/api/programas", await ProgramaValidoAsync()))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task RN12_DireccionSinOtp_403()
    {
        var r = await _api.Cliente("Direccion", con2FA: false).PostAsJsonAsync("/api/programas", await ProgramaValidoAsync());

        r.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task DireccionConOtp_Registra201()
    {
        var r = await _api.Cliente("Direccion").PostAsJsonAsync("/api/programas", await ProgramaValidoAsync());

        r.StatusCode.Should().Be(HttpStatusCode.Created);
    }
}

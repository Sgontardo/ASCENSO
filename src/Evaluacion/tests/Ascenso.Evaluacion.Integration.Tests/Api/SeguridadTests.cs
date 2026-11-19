using System.Net;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Integration.Tests.Apoyo;

namespace Ascenso.Evaluacion.Integration.Tests.Api;

/// <summary>Autenticación con el JWT de Keycloak y política del comité: rol Coordinador + verificación en dos pasos.</summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class SeguridadTests : IDisposable
{
    private readonly ApiDePrueba _api;
    private readonly ProgramaId _programa = ProgramaId.Nuevo();

    public SeguridadTests(BaseDeDatosFixture bd) => _api = new ApiDePrueba(bd);

    public void Dispose() => _api.Dispose();

    private string Ruta => $"/api/evaluacion/programas/{_programa.Valor}/comite";

    [Fact]
    public async Task SinToken_Responde401()
    {
        var respuesta = await _api.CreateClient().GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task TokenFirmadoPorOtro_Responde401()
    {
        var falso = ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Coordinador" }, new[] { _programa })[..^4] + "AAAA";

        var respuesta = await _api.ConToken(falso).GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task CoordinadorSinVerificacionEnDosPasos_Responde403()
    {
        var token = ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "Coordinador" }, new[] { _programa }, conSegundoFactor: false);

        var respuesta = await _api.ConToken(token).GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task UsuarioQueNoEsCoordinador_Responde403()
    {
        var token = ApiDePrueba.Token(UsuarioId.Nuevo(), new[] { "MiembroDelComite" }, new[] { _programa });

        var respuesta = await _api.ConToken(token).GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task CoordinadorDelPrograma_ConDosPasos_Responde200()
    {
        var respuesta = await _api.ComoCoordinador(_programa).GetAsync(Ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        respuesta.Headers.Should().ContainKey("X-Correlation-Id");
    }
}

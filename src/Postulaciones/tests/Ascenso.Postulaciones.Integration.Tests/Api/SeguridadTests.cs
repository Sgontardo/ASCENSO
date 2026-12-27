using System.Net;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

/// <summary>
/// Autenticación con Keycloak (D-A1-06): el rol viaja en <c>realm_access.roles</c> y la política del
/// postulante exige además <c>email_verified</c> (RD-101).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public class SeguridadTests
{
    private readonly BaseDeDatosFixture _bd;

    public SeguridadTests(BaseDeDatosFixture bd) => _bd = bd;

    [Fact]
    public async Task Autorizar_SinToken_Retorna401()
    {
        using var api = new ApiDePrueba(_bd);
        using var cliente = api.CreateClient();

        var respuesta = await cliente.GetAsync("/perfil");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Autorizar_TokenSinCorreoVerificado_Retorna403()
    {
        using var api = new ApiDePrueba(_bd);
        using var cliente = api.ConToken(ApiDePrueba.Token(
            $"sub-sin-verificar-{Guid.NewGuid():N}",
            new[] { "Postulante" },
            correoVerificado: false));

        var respuesta = await cliente.GetAsync("/perfil");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Autorizar_RolEnRealmAccessYCorreoVerificado_PermiteAcceso()
    {
        using var api = new ApiDePrueba(_bd);
        using var cliente = api.ConToken(ApiDePrueba.Token(
            $"sub-verificado-{Guid.NewGuid():N}",
            new[] { "Postulante" }));

        var respuesta = await cliente.GetAsync("/perfil");

        // No hay perfil todavía: lo importante es que no se rechazó por autorización.
        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Autorizar_CorreoVerificadoEnMayusculas_PermiteAcceso()
    {
        using var api = new ApiDePrueba(_bd);
        using var cliente = api.ConToken(ApiDePrueba.Token(
            $"sub-verificado-mayusculas-{Guid.NewGuid():N}",
            new[] { "Postulante" },
            correoVerificadoTexto: "True"));

        var respuesta = await cliente.GetAsync("/perfil");

        respuesta.StatusCode.Should().Be(HttpStatusCode.NotFound,
            "el valor del claim no debe depender de la capitalización");
    }

    [Fact]
    public async Task Autorizar_SinRolDePostulante_Retorna403()
    {
        using var api = new ApiDePrueba(_bd);
        using var cliente = api.ConToken(ApiDePrueba.Token(
            $"sub-otro-rol-{Guid.NewGuid():N}",
            new[] { "Coordinador de programa" }));

        var respuesta = await cliente.GetAsync("/perfil");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}

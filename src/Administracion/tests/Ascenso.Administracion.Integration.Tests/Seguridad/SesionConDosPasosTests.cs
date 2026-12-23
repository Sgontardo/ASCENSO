using System.Net;
using System.Net.Http.Json;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;

namespace Ascenso.Administracion.Integration.Tests.Seguridad;

/// <summary>HU-74: una sesión del personal sin segundo factor no opera en ningún endpoint protegido (CA-74.1, CA-74.4).</summary>
public sealed class SesionConDosPasosTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public SesionConDosPasosTests(ApiDePrueba api) => _api = api;

    [Theory]
    [InlineData("Coordinador", "api/conflictos-de-interes/mios")]
    [InlineData("AdministradorFinanciero", "api/conflictos-de-interes/mios")]
    [InlineData("MiembroDelComite", "api/identidad/usuarios")]
    [InlineData("Direccion", "api/identidad/usuarios")]
    [InlineData("PersonalInterno", "api/identidad/tipos-de-usuario")]
    public async Task PersonalSinSegundoFactor_Recibe401ConElIndicadorDeVerificacion(string rol, string ruta)
    {
        var respuesta = await _api.ClienteDe(rol, conSegundoFactor: false).GetAsync(ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        respuesta.Headers.WwwAuthenticate.ToString().Should().Contain("insufficient_user_authentication");
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Be("Sesion.SegundoFactorRequerido");
    }

    [Fact]
    public async Task ConSegundoFactor_LaSolicitudSigueSuCurso()
    {
        var respuesta = await _api.ClienteDe("Coordinador").GetAsync("api/conflictos-de-interes/mios");
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    [Fact]
    public async Task PostulanteSinSegundoFactor_NoSeLePide()
    {
        // El postulante no tiene permiso para esta operación (403), pero no se le lleva a la verificación (CA-74.5).
        var respuesta = await _api.ClienteDe("Postulante", conSegundoFactor: false).GetAsync("api/conflictos-de-interes/mios");
        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task RutasAnonimas_SinSesion_SiguenAbiertas()
    {
        var respuesta = await _api.ClienteDe("Direccion", conSegundoFactor: false).GetAsync("api/calendario/periodos");
        respuesta.StatusCode.Should().NotBe(HttpStatusCode.Unauthorized);
    }
}

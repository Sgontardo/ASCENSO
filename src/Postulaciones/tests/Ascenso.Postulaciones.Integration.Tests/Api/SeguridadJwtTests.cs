using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Integration.Tests.Apoyo;

namespace Ascenso.Postulaciones.Integration.Tests.Api;

/// <summary>
/// Contratos internos de Postulaciones: ValidIssuers (emisor interno y público), audiencia por defecto
/// postulaciones-api y roles aceptados (Coordinador / Coordinador de programa).
/// </summary>
[Collection(ColeccionBaseDeDatos.Nombre)]
public sealed class SeguridadJwtTests(BaseDeDatosFixture bd)
{
    private const string EmisorPublico = "https://publico.ascenso.test/realms/ascenso";
    private const string EmisorTercero = "https://tercero.ascenso.test/realms/ascenso";

    [Fact]
    public async Task ValidIssuers_acepta_emisor_interno_y_publico_con_audiencia_por_defecto()
    {
        using var api = new ApiDePrueba(bd, audiencia: null, emisorPublico: EmisorPublico);
        using var conPublico = api.ConToken(ApiDePrueba.Token(
            $"sub-publico-{Guid.NewGuid():N}", ["Postulante"], issuer: EmisorPublico, audiencia: "postulaciones-api"));
        using var conInterno = api.ConToken(ApiDePrueba.Token(
            $"sub-interno-{Guid.NewGuid():N}", ["Postulante"], issuer: ApiDePrueba.Emisor, audiencia: "postulaciones-api"));

        (await conPublico.GetAsync("/perfil")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await conInterno.GetAsync("/perfil")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ValidIssuers_rechaza_emisor_tercero_con_401()
    {
        using var api = new ApiDePrueba(bd, audiencia: "postulaciones-api", emisorPublico: EmisorPublico);
        using var tercero = api.ConToken(ApiDePrueba.Token(
            $"sub-tercero-{Guid.NewGuid():N}", ["Postulante"], issuer: EmisorTercero, audiencia: "postulaciones-api"));

        (await tercero.GetAsync("/perfil")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Audiencia_por_defecto_es_postulaciones_api_y_rechaza_la_anterior()
    {
        using var api = new ApiDePrueba(bd, audiencia: null);
        using var anterior = api.ConToken(ApiDePrueba.Token(
            $"sub-audiencia-vieja-{Guid.NewGuid():N}", ["Postulante"], audiencia: "ascenso-postulaciones"));
        using var actual = api.ConToken(ApiDePrueba.Token(
            $"sub-audiencia-nueva-{Guid.NewGuid():N}", ["Postulante"], audiencia: "postulaciones-api"));

        (await anterior.GetAsync("/perfil")).StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await actual.GetAsync("/perfil")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Politica_lectura_de_ciclos_acepta_rol_Coordinador_con_otp()
    {
        using var api = new ApiDePrueba(bd);
        using var coordinador = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Coordinador"], segundoFactor: true));
        using var sinOtp = api.ConToken(ApiDePrueba.Token(
            Guid.NewGuid().ToString(), ["Coordinador"], segundoFactor: false));

        (await coordinador.GetAsync($"/ciclos/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await sinOtp.GetAsync($"/ciclos/{Guid.NewGuid()}")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Busqueda_de_postulantes_permite_servicio_interno_o_personal_con_otp()
    {
        using var api = new ApiDePrueba(bd);
        using var servicio = api.ConToken(ApiDePrueba.Token("servicio", ["ServicioInterno"]));
        using var personalSinOtp = api.ConToken(ApiDePrueba.Token(Guid.NewGuid().ToString(), ["Direccion"]));
        using var personalConOtp = api.ConToken(ApiDePrueba.Token(Guid.NewGuid().ToString(), ["Direccion"], segundoFactor: true));

        (await servicio.GetAsync("/internos/postulantes/buscar?termino=ab")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await personalConOtp.GetAsync("/internos/postulantes/buscar?termino=ab")).StatusCode.Should().Be(HttpStatusCode.OK);
        (await personalSinOtp.GetAsync("/internos/postulantes/buscar?termino=ab")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }
}

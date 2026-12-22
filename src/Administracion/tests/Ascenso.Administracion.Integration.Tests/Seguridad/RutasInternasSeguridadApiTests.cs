using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Ascenso.Administracion.Integration.Tests.Usuarios;

namespace Ascenso.Administracion.Integration.Tests.Seguridad;

/// <summary>
/// RF-37 / HU-74 / HU-77 / RD-23: las 7 rutas internas restantes de Administración exigen
/// <c>PoliticaServicioInterno</c> (JWT de servicio con rol Integracion o ServicioInterno, audiencia
/// administracion-api y sin amr=otp) y rechazan llamadas anónimas o de roles humanos.
/// </summary>
public sealed class RutasInternasSeguridadApiTests : IClassFixture<ApiDePrueba>
{
    private static readonly string[] Rutas =
    [
        "contexto", "decidir", "accesos-denegados", "permisos", "contacto", "conflictos", "eventos"
    ];

    private readonly ApiDePrueba _api;

    public RutasInternasSeguridadApiTests(ApiDePrueba api) => _api = api;

    public static IEnumerable<object[]> TodasLasRutas => Rutas.Select(ruta => new object[] { ruta });

    public static IEnumerable<object[]> RutasYServicios => Rutas
        .SelectMany(ruta => new[] { "Integracion", "ServicioInterno" }.Select(rol => new object[] { ruta, rol }));

    [Theory]
    [MemberData(nameof(TodasLasRutas))]
    public async Task RutaInterna_SinJwt_Responde401(string ruta)
    {
        var respuesta = await EnviarRutaAsync(_api.CreateClient(), ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(TodasLasRutas))]
    public async Task RutaInterna_AudienciaInvalida_Responde401(string ruta)
    {
        var cliente = _api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ApiDePrueba.Token(new[] { "Integracion" }, conSegundoFactor: false, audiencia: "otra-api"));

        var respuesta = await EnviarRutaAsync(cliente, ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Theory]
    [MemberData(nameof(TodasLasRutas))]
    public async Task RutaInterna_RolHumano_Responde403(string ruta)
    {
        var respuesta = await EnviarRutaAsync(_api.ClienteDe("Coordinador"), ruta);

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Theory]
    [MemberData(nameof(RutasYServicios))]
    public async Task RutaInterna_RolDeServicioSinOtp_Responde200(string ruta, string rol)
    {
        var cliente = _api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(
            "Bearer", ApiDePrueba.Token(new[] { rol }, conSegundoFactor: false));

        var respuesta = await EnviarRutaAsync(cliente, ruta);

        var esperado = ruta == "accesos-denegados" ? HttpStatusCode.NoContent : HttpStatusCode.OK;
        respuesta.StatusCode.Should().Be(esperado, await respuesta.Content.ReadAsStringAsync());
    }

    private HttpClient Direccion => _api.ClienteDe("Direccion");

    private async Task<HttpResponseMessage> EnviarRutaAsync(HttpClient cliente, string ruta)
    {
        switch (ruta)
        {
            case "contexto":
                return await cliente.GetAsync($"internos/autorizacion/contexto/{Guid.NewGuid()}?roles=Coordinador");
            case "decidir":
                return await cliente.PostAsJsonAsync("internos/autorizacion/decidir", new
                {
                    usuarioId = Guid.NewGuid(), roles = new[] { "Coordinador" }, segundoFactor = true,
                    permiso = "VerificarPostulaciones", programaId = Guid.NewGuid(), personaId = (Guid?)null,
                    propietarioId = (Guid?)null, sensible = true, servicio = "Pruebas"
                });
            case "accesos-denegados":
                return await cliente.PostAsJsonAsync("internos/autorizacion/accesos-denegados", new
                {
                    usuarioId = Guid.NewGuid(), operacion = "RevocarBecas", motivo = "SinPermiso", servicio = "Pruebas"
                });
            case "permisos":
            case "contacto":
                var usuarioId = await CrearUsuarioAsync();
                return await cliente.GetAsync(ruta == "permisos"
                    ? $"internos/usuarios/{usuarioId}/permisos"
                    : $"internos/usuarios/{usuarioId}/contacto");
            case "conflictos":
                return await cliente.GetAsync(
                    $"api/conflictos-de-interes?declaranteId={Guid.NewGuid()}&postulanteId={Guid.NewGuid()}");
            case "eventos":
                return await cliente.PostAsJsonAsync("internos/eventos", new
                {
                    eventoId = Guid.NewGuid(), tipo = "EventoDeSeguridad", origen = "Ascenso.Pruebas",
                    ocurridoEn = DateTimeOffset.UtcNow, correlacion = "seguridad",
                    contenido = new { valor = 1 }
                });
            default:
                throw new ArgumentOutOfRangeException(nameof(ruta), ruta, "Ruta de prueba desconocida.");
        }
    }

    private async Task<Guid> CrearUsuarioAsync()
    {
        var respuesta = await Direccion.PostAsJsonAsync("api/identidad/usuarios",
            new AltaDeUsuarioSolicitudPrueba("Persona de servicio", $"servicio-{Guid.NewGuid():N}@fundacion.test",
                TipoDeUsuario.Coordinador, TipoDeAlcance.Todos, Array.Empty<Guid>(), false, null));
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<UsuarioDto>(ApiJson.Opciones))!.Id;
    }
}

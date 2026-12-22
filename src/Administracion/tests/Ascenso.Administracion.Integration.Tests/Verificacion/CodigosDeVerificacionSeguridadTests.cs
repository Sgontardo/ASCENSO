using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Hosting;

namespace Ascenso.Administracion.Integration.Tests.Verificacion;

/// <summary>
/// HU-41/HU-43 y contrato §5.4: los endpoints de OTP exigen JWT M2M (Integracion/ServicioInterno), sin 2FA y con
/// restricción opcional de azp mediante ADMINISTRACION_OTP_CLIENTES_PERMITIDOS.
/// </summary>
public sealed class CodigosDeVerificacionSeguridadTests : IClassFixture<ApiDePrueba>
{
    private const string Operacion = "ConfirmarDesembolso";
    private readonly ApiDePrueba _api;

    public CodigosDeVerificacionSeguridadTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Emitir_SinToken_Responde401()
    {
        var respuesta = await _api.CreateClient().PostAsJsonAsync("api/identidad/otp/emitir",
            new { actorId = Guid.NewGuid(), operacion = Operacion, huella = "h1" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Validar_SinToken_Responde401()
    {
        var respuesta = await _api.CreateClient().PostAsJsonAsync("api/identidad/otp/validar",
            new { actorId = Guid.NewGuid(), operacion = Operacion, huella = "h1", codigo = "000000" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Emitir_AudienciaInvalida_Responde401()
    {
        var cliente = _api.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(new[] { "Integracion" }, conSegundoFactor: false, audiencia: "otra-api"));

        var respuesta = await cliente.PostAsJsonAsync("api/identidad/otp/emitir",
            new { actorId = Guid.NewGuid(), operacion = Operacion, huella = "h1" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Emitir_RolHumanoConSegundoFactor_Responde403()
    {
        var respuesta = await _api.ClienteDe("Direccion").PostAsJsonAsync("api/identidad/otp/emitir",
            new { actorId = Guid.NewGuid(), operacion = Operacion, huella = "h1" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Emitir_AzpFueraDePermitidos_Responde403()
    {
        using var host = HostConClientesPermitidos("desembolsos-identidad,gestion-becas-identidad");
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(new[] { "Integracion" }, conSegundoFactor: false, azp: "otro-cliente"));

        var respuesta = await cliente.PostAsJsonAsync("api/identidad/otp/emitir",
            new { actorId = Guid.NewGuid(), operacion = Operacion, huella = "h1" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("Acceso.ClienteNoAutorizado");
    }

    [Fact]
    public async Task Validar_AzpFueraDePermitidos_Responde403()
    {
        using var host = HostConClientesPermitidos("desembolsos-identidad");
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(new[] { "ServicioInterno" }, conSegundoFactor: false, azp: "otro-cliente"));

        var respuesta = await cliente.PostAsJsonAsync("api/identidad/otp/validar",
            new { actorId = Guid.NewGuid(), operacion = Operacion, huella = "h1", codigo = "000000" });

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("Acceso.ClienteNoAutorizado");
    }

    [Fact]
    public async Task EmitirYValidar_IntegracionSinSegundoFactorYAzpPermitido_Responde200()
    {
        using var host = HostConClientesPermitidos("desembolsos-identidad");
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(new[] { "Integracion" }, conSegundoFactor: false, azp: "DESEMBOLSOS-IDENTIDAD"));
        var actor = Guid.NewGuid();

        var emision = await cliente.PostAsJsonAsync("api/identidad/otp/emitir",
            new { actorId = actor, operacion = Operacion, huella = "h1" });
        emision.StatusCode.Should().Be(HttpStatusCode.OK);
        var codigo = _api.Codigos.UltimoPara($"{actor}@ascenso.local");

        var validacion = await cliente.PostAsJsonAsync("api/identidad/otp/validar",
            new { actorId = actor, operacion = Operacion, huella = "h1", codigo });
        validacion.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> HostConClientesPermitidos(string permitidos) =>
        _api.WithWebHostBuilder(builder => builder.UseSetting("ADMINISTRACION_OTP_CLIENTES_PERMITIDOS", permitidos));
}

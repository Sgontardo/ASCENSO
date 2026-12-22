using System.Net;
using System.Net.Http.Json;
using Ascenso.GestionDeBecas.Application;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure;
using Ascenso.GestionDeBecas.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

public class ServicioOtpIdentidadTests
{
    private sealed class ManejadorRegistro : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public ManejadorRegistro(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        public List<string> Rutas { get; } = [];
        public List<string?> Autorizaciones { get; } = [];
        public List<string?> Cuerpos { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Rutas.Add(request.RequestUri!.AbsolutePath);
            Autorizaciones.Add(request.Headers.Authorization?.ToString());
            Cuerpos.Add(request.Content is null ? null : await request.Content.ReadAsStringAsync(ct));
            return _responder(request);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode estado, object cuerpo) =>
        new(estado) { Content = JsonContent.Create(cuerpo) };

    private static (ServiceProvider Proveedor, ManejadorRegistro Identidad, ManejadorRegistro Keycloak) CrearProveedorM2M(
        Func<HttpRequestMessage, HttpResponseMessage> identidad,
        Func<HttpRequestMessage, HttpResponseMessage>? keycloak = null,
        bool conCredenciales = true)
    {
        var sufijo = Guid.NewGuid().ToString("N");
        var datos = new Dictionary<string, string?>
        {
            ["ConnectionStrings:GestionDeBecas"] =
                "Host=localhost;Port=5432;Database=prueba;Username=prueba;Password=prueba",
            ["IDENTIDAD_URL"] = "http://identidad.test",
            ["KEYCLOAK_URL"] = $"http://keycloak-{sufijo}.test",
            ["KEYCLOAK_REALM"] = $"ascenso-{sufijo}",
            ["Hangfire:Habilitado"] = "false"
        };
        if (conCredenciales)
        {
            datos["GESTION_BECAS_IDENTIDAD_CLIENT_ID"] = $"gestion-becas-identidad-{sufijo}";
            datos["GESTION_BECAS_IDENTIDAD_CLIENT_SECRET"] = "secreto-de-prueba";
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection(datos).Build();
        var identidadFalso = new ManejadorRegistro(identidad);
        var keycloakFalso = new ManejadorRegistro(keycloak ?? (_ => Json(HttpStatusCode.OK,
            new { access_token = "token-m2m", expires_in = 300 })));

        var servicios = new ServiceCollection();
        servicios.AddSingleton<IConfiguration>(config);
        servicios.AddLogging();
        servicios.AddGestionDeBecasApplication();
        servicios.AddGestionDeBecasInfrastructure(config);
        servicios.AddHttpClient<IServicioOtp, ServicioOtpIdentidad>()
            .ConfigurePrimaryHttpMessageHandler(() => identidadFalso);
        servicios.AddHttpClient(ManejadorDeTokenDeServicio.NombreClienteToken)
            .ConfigurePrimaryHttpMessageHandler(() => keycloakFalso);
        return (servicios.BuildServiceProvider(), identidadFalso, keycloakFalso);
    }

    [Fact]
    public async Task EmitirYValidar_ConCredencialesM2M_EnviaBearerSinReintentos()
    {
        var vence = DateTimeOffset.UtcNow.AddMinutes(5);
        var (proveedor, identidad, keycloak) = CrearProveedorM2M(req =>
            req.RequestUri!.AbsolutePath.EndsWith("/emitir")
                ? Json(HttpStatusCode.OK, new { venceEn = vence })
                : Json(HttpStatusCode.OK, new { validadoEn = DateTimeOffset.UtcNow }));
        using var proveedorDescartable = proveedor;
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<IServicioOtp>();
        var actor = Guid.NewGuid();

        var emision = await servicio.EmitirAsync(actor, "Op", "H", default);
        var validacion = await servicio.ValidarAsync(actor, "Op", "H", "123456", default);

        emision.EsExito.Should().BeTrue();
        validacion.EsExito.Should().BeTrue();
        identidad.Rutas.Should().Equal("/api/identidad/otp/emitir", "/api/identidad/otp/validar");
        identidad.Autorizaciones.Should().OnlyContain(a => a == "Bearer token-m2m");
        keycloak.Rutas.Should().ContainSingle();
        keycloak.Rutas[0].Should().EndWith("/protocol/openid-connect/token");
        keycloak.Cuerpos[0].Should().Contain("grant_type=client_credentials");
        keycloak.Cuerpos[0].Should().Contain("client_id=gestion-becas-identidad-");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task EmitirYValidar_AnteRechazoDeIdentidad_DevuelveServicioNoDisponible(HttpStatusCode estado)
    {
        var (proveedor, identidad, _) = CrearProveedorM2M(_ => new HttpResponseMessage(estado));
        using var proveedorDescartable = proveedor;
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<IServicioOtp>();
        var actor = Guid.NewGuid();

        var emision = await servicio.EmitirAsync(actor, "Op", "H", default);
        var validacion = await servicio.ValidarAsync(actor, "Op", "H", "123456", default);

        emision.EsFallo.Should().BeTrue();
        emision.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
        emision.Error.Codigo.Should().NotBe("Otp.Incorrecto");
        validacion.EsFallo.Should().BeTrue();
        validacion.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
        validacion.Error.Codigo.Should().NotBe("Otp.Incorrecto");
        identidad.Rutas.Should().HaveCount(2);
    }

    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    public async Task EmitirYValidar_CuandoKeycloakFalla_DevuelveServicioNoDisponible(HttpStatusCode estadoKeycloak)
    {
        var (proveedor, identidad, keycloak) = CrearProveedorM2M(
            _ => new HttpResponseMessage(HttpStatusCode.OK),
            _ => new HttpResponseMessage(estadoKeycloak));
        using var proveedorDescartable = proveedor;
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<IServicioOtp>();
        var actor = Guid.NewGuid();

        var emision = await servicio.EmitirAsync(actor, "Op", "H", default);
        var validacion = await servicio.ValidarAsync(actor, "Op", "H", "123456", default);

        emision.EsFallo.Should().BeTrue();
        emision.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
        emision.Error.Codigo.Should().NotBe("Otp.Incorrecto");
        validacion.EsFallo.Should().BeTrue();
        validacion.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
        validacion.Error.Codigo.Should().NotBe("Otp.Incorrecto");
        identidad.Rutas.Should().BeEmpty();
        keycloak.Rutas.Should().HaveCount(2);
    }

    [Fact]
    public async Task EmitirYValidar_SinCredencialesM2M_EnviaSinCabecera()
    {
        var vence = DateTimeOffset.UtcNow.AddMinutes(5);
        var (proveedor, identidad, keycloak) = CrearProveedorM2M(req =>
            req.RequestUri!.AbsolutePath.EndsWith("/emitir")
                ? Json(HttpStatusCode.OK, new { venceEn = vence })
                : Json(HttpStatusCode.OK, new { validadoEn = DateTimeOffset.UtcNow }),
            conCredenciales: false);
        using var proveedorDescartable = proveedor;
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<IServicioOtp>();
        var actor = Guid.NewGuid();

        var emision = await servicio.EmitirAsync(actor, "Op", "H", default);
        var validacion = await servicio.ValidarAsync(actor, "Op", "H", "123456", default);

        emision.EsExito.Should().BeTrue();
        validacion.EsExito.Should().BeTrue();
        identidad.Autorizaciones.Should().OnlyContain(a => a == null);
        keycloak.Rutas.Should().BeEmpty();
    }

    [Fact]
    public async Task Emitir_Ante401DeIdentidad_InvalidaTokenYSolicitaNuevo()
    {
        var llamadasIdentidad = 0;
        var tokens = 0;
        var (proveedor, identidad, keycloak) = CrearProveedorM2M(
            _ => ++llamadasIdentidad == 1
                ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
                : Json(HttpStatusCode.OK, new { venceEn = DateTimeOffset.UtcNow.AddMinutes(5) }),
            _ => Json(HttpStatusCode.OK, new { access_token = $"token-{++tokens}", expires_in = 300 }));
        using var proveedorDescartable = proveedor;
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<IServicioOtp>();
        var actor = Guid.NewGuid();

        var primero = await servicio.EmitirAsync(actor, "Op", "H", default);
        var segundo = await servicio.EmitirAsync(actor, "Op", "H", default);

        primero.EsFallo.Should().BeTrue();
        primero.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
        segundo.EsExito.Should().BeTrue();
        identidad.Rutas.Should().HaveCount(2);
        identidad.Autorizaciones.Should().Equal("Bearer token-1", "Bearer token-2");
        keycloak.Rutas.Should().HaveCount(2);
    }
}

using System.Net;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;

namespace Ascenso.Desembolsos.Integration.Tests.Seguridad;

public class ServicioOtpIdentidadTests
{
    private sealed class ManejadorHttpFalso : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;
        public ManejadorHttpFalso(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(_responder(request));
    }

    private static ServicioOtpIdentidad Crear(Func<HttpRequestMessage, HttpResponseMessage> responder)
    {
        var http = new HttpClient(new ManejadorHttpFalso(responder)) { BaseAddress = new Uri("http://identidad.test/") };
        return new(http, NullLogger<ServicioOtpIdentidad>.Instance);
    }

    [Fact]
    public async Task Emitir_y_validar_exitosos_devuelven_emision_y_comprobante()
    {
        var vence = ApoyoDePersistencia.Ahora.AddMinutes(5);
        var svc = Crear(req => req.RequestUri!.AbsolutePath.EndsWith("/emitir")
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { venceEn = vence }) }
            : new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(new { validadoEn = ApoyoDePersistencia.Ahora }) });

        var actor = Guid.NewGuid();
        var emision = await svc.EmitirAsync(actor, OperacionesSensibles.ModificarDatosDePago, "H1", default);
        var comp = await svc.ValidarAsync(actor, OperacionesSensibles.ModificarDatosDePago, "H1", "123456", default);

        emision.EsExito.Should().BeTrue();
        emision.Valor.VenceEn.Should().Be(vence);
        comp.EsExito.Should().BeTrue();
        comp.Valor.ActorId.Should().Be(actor);
    }

    [Fact]
    public async Task Error_de_negocio_y_5xx_se_mapean_a_OtpErrors()
    {
        var svcIncorrecto = Crear(_ => new HttpResponseMessage(HttpStatusCode.UnprocessableEntity)
        {
            Content = JsonContent.Create(new { codigo = "Otp.Incorrecto", intentosRestantes = 2 })
        });
        var r1 = await svcIncorrecto.ValidarAsync(Guid.NewGuid(), "Op", "H", "000000", default);
        r1.Error.Should().Be(OtpErrors.Incorrecto(2));

        var svcCaido = Crear(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
        var r2 = await svcCaido.ValidarAsync(Guid.NewGuid(), "Op", "H", "000000", default);
        r2.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
    }

    [Fact]
    public async Task Falla_de_red_devuelve_ServicioNoDisponible()
    {
        var svc = Crear(_ => throw new HttpRequestException("red caída"));
        var r = await svc.EmitirAsync(Guid.NewGuid(), "Op", "H", default);
        r.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
    }

    [Theory]
    [InlineData(429, "Otp.DemasiadasSolicitudes", "Otp.DemasiadasSolicitudes")]
    [InlineData(429, null, "Otp.DemasiadasSolicitudes")]
    [InlineData(400, "Validacion.Datos", "Validacion.Datos")]
    [InlineData(422, "Otp.SinCorreo", "Otp.SinCorreo")]
    [InlineData(422, "Otp.Vencido", "Otp.Vencido")]
    [InlineData(422, "Otp.IntentosAgotados", "Otp.IntentosAgotados")]
    [InlineData(422, "Otp.YaUsado", "Otp.YaUsado")]
    [InlineData(422, "Otp.NoSolicitado", "Otp.NoSolicitado")]
    [InlineData(422, "Otro", "Otp.ServicioNoDisponible")]
    [InlineData(503, "Integracion.DirectorioDeCuentasNoDisponible", "Otp.ServicioNoDisponible")]
    [InlineData(503, "Integracion.EnvioDeCodigoNoDisponible", "Otp.ServicioNoDisponible")]
    [InlineData(200, null, "Otp.ServicioNoDisponible")]
    [InlineData(200, "Incompleto", "Otp.ServicioNoDisponible")]
    public async Task Respeta_el_contrato_en_ambas_operaciones(int estado, string? codigo, string esperado)
    {
        var servicio = Crear(_ => new HttpResponseMessage((HttpStatusCode)estado)
        {
            Content = codigo is null ? new StringContent("") : JsonContent.Create(new { codigo })
        });
        var actor = Guid.NewGuid();
        (await servicio.EmitirAsync(actor, "Op", "H", default)).Error.Codigo.Should().Be(esperado);
        (await servicio.ValidarAsync(actor, "Op", "H", "123456", default)).Error.Codigo.Should().Be(esperado);
    }

    [Fact]
    public async Task Distingue_timeout_de_cancelacion()
    {
        var servicio = Crear(_ => throw new TaskCanceledException());
        var resultado = await servicio.EmitirAsync(Guid.NewGuid(), "Op", "H", default);
        resultado.Error.Codigo.Should().Be(OtpErrors.CodigoServicioNoDisponible);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            servicio.EmitirAsync(Guid.NewGuid(), "Op", "H", new CancellationToken(true)));
    }

    private sealed class ManejadorRegistro : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public ManejadorRegistro(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        public List<string> Rutas { get; } = new();
        public List<string?> Autorizaciones { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Rutas.Add(request.RequestUri!.AbsolutePath);
            Autorizaciones.Add(request.Headers.Authorization?.ToString());
            return Task.FromResult(_responder(request));
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode estado, object cuerpo) =>
        new(estado) { Content = JsonContent.Create(cuerpo) };

    private static (ServiceProvider Proveedor, ManejadorRegistro Identidad, ManejadorRegistro Keycloak) CrearProveedorM2M(
        Func<HttpRequestMessage, HttpResponseMessage> identidad,
        Func<HttpRequestMessage, HttpResponseMessage>? keycloak = null,
        bool conCredenciales = true)
    {
        var datos = new Dictionary<string, string?>
        {
            ["IDENTIDAD_URL"] = "http://identidad.test",
            ["KEYCLOAK_URL"] = "http://keycloak.test",
            ["KEYCLOAK_REALM"] = "ascenso"
        };
        if (conCredenciales)
        {
            datos["DESEMBOLSOS_IDENTIDAD_CLIENT_ID"] = "desembolsos-identidad";
            datos["DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET"] = "secreto-de-prueba";
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection(datos).Build();
        var identidadFalso = new ManejadorRegistro(identidad);
        var keycloakFalso = new ManejadorRegistro(keycloak ?? (_ => Json(HttpStatusCode.OK,
            new { access_token = "token-m2m", expires_in = 300 })));

        var servicios = new ServiceCollection();
        servicios.AddSingleton<IConfiguration>(config);
        servicios.AddLogging();
        servicios.AgregarServicioOtp(config, esDesarrollo: true);
        servicios.AddHttpClient<IServicioOtp, ServicioOtpIdentidad>()
            .ConfigurePrimaryHttpMessageHandler(() => identidadFalso);
        servicios.AddHttpClient(ProveedorDeTokenDeServicio.NombreCliente)
            .ConfigurePrimaryHttpMessageHandler(() => keycloakFalso);
        return (servicios.BuildServiceProvider(), identidadFalso, keycloakFalso);
    }

    [Fact]
    public async Task EmitirYValidar_ConCredencialesM2M_EnviaBearerSinReintentos()
    {
        var vence = ApoyoDePersistencia.Ahora.AddMinutes(5);
        var (proveedor, identidad, keycloak) = CrearProveedorM2M(req =>
            req.RequestUri!.AbsolutePath.EndsWith("/emitir")
                ? Json(HttpStatusCode.OK, new { venceEn = vence })
                : Json(HttpStatusCode.OK, new { validadoEn = ApoyoDePersistencia.Ahora }));
        using var _ = proveedor;
        using var alcance = proveedor.CreateScope();
        var servicio = alcance.ServiceProvider.GetRequiredService<IServicioOtp>();
        var actor = Guid.NewGuid();

        var emision = await servicio.EmitirAsync(actor, "Op", "H", default);
        var validacion = await servicio.ValidarAsync(actor, "Op", "H", "123456", default);

        emision.EsExito.Should().BeTrue();
        validacion.EsExito.Should().BeTrue();
        identidad.Rutas.Should().HaveCount(2);
        identidad.Autorizaciones.Should().OnlyContain(a => a == "Bearer token-m2m");
        keycloak.Rutas.Should().ContainSingle();
        keycloak.Rutas[0].Should().EndWith("/protocol/openid-connect/token");
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    public async Task EmitirYValidar_Ante401O403_DevuelveServicioNoDisponible(HttpStatusCode estado)
    {
        var (proveedor, identidad, _) = CrearProveedorM2M(_ => new HttpResponseMessage(estado));
        using var _ = proveedor;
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
        using var _ = proveedor;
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
        var vence = ApoyoDePersistencia.Ahora.AddMinutes(5);
        var (proveedor, identidad, keycloak) = CrearProveedorM2M(req =>
            req.RequestUri!.AbsolutePath.EndsWith("/emitir")
                ? Json(HttpStatusCode.OK, new { venceEn = vence })
                : Json(HttpStatusCode.OK, new { validadoEn = ApoyoDePersistencia.Ahora }),
            conCredenciales: false);
        using var _ = proveedor;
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
}

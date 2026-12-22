using System.Net;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Infrastructure.ReportesFinancieros;
using Ascenso.Desembolsos.Infrastructure.Revisiones;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Integration.Tests.Seguridad;

public sealed class AutenticacionM2MTests
{
    private sealed class RegistroDeSolicitudes : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, HttpResponseMessage> _responder;

        public RegistroDeSolicitudes(Func<HttpRequestMessage, HttpResponseMessage> responder) => _responder = responder;

        public List<(string Ruta, string? Autorizacion, string? Cuerpo)> Solicitudes { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var cuerpo = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
            Solicitudes.Add((request.RequestUri!.AbsolutePath, request.Headers.Authorization?.ToString(), cuerpo));
            return _responder(request);
        }
    }

    private static HttpResponseMessage Json(HttpStatusCode estado, object cuerpo) =>
        new(estado) { Content = JsonContent.Create(cuerpo) };

    private static HttpResponseMessage TokenDeServicio() =>
        Json(HttpStatusCode.OK, new { access_token = "token-m2m", expires_in = 300 });

    private static IConfiguration ConfiguracionInfraestructura(bool conCredenciales = true)
    {
        var datos = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Desembolsos"] = "Host=localhost;Database=prueba;Username=prueba;Password=prueba",
            ["SEGUIMIENTO_SIMULADO"] = "true",
            ["AREA7_CALENDARIO_SIMULADO"] = "true",
            ["AREA3_PROGRAMAS_SIMULADO"] = "true",
            ["IDENTIDAD_SIMULADO"] = "true",
            ["Hangfire:Habilitado"] = "false",
            ["DESEMBOLSOS_ARCHIVOS_SIMULADOS"] = "true",
            ["AREA7_AUTORIZACION_URL"] = "http://autorizacion.prueba",
            ["KEYCLOAK_URL"] = "http://keycloak.prueba",
            ["KEYCLOAK_REALM"] = "ascenso"
        };
        if (conCredenciales)
        {
            datos["DESEMBOLSOS_IDENTIDAD_CLIENT_ID"] = "desembolsos-identidad";
            datos["DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET"] = "secreto-identidad";
        }
        return new ConfigurationBuilder().AddInMemoryCollection(datos).Build();
    }

    private static IConfiguration ConfiguracionRevisiones(bool conCredenciales = true)
    {
        var datos = new Dictionary<string, string?>
        {
            ["AREA7_AUTORIZACION_URL"] = "http://autorizacion.prueba",
            ["KEYCLOAK_URL"] = "http://keycloak.prueba",
            ["KEYCLOAK_REALM"] = "ascenso",
            ["AVISOS_HORA"] = "08:00"
        };
        if (conCredenciales)
        {
            datos["DESEMBOLSOS_IDENTIDAD_CLIENT_ID"] = "desembolsos-identidad";
            datos["DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET"] = "secreto-identidad";
        }
        return new ConfigurationBuilder().AddInMemoryCollection(datos).Build();
    }

    private static IConfiguration ConfiguracionMensajeria(bool conCredenciales = true)
    {
        var datos = new Dictionary<string, string?>
        {
            ["EVENTOS_DESTINOS"] = "http://comunicaciones.prueba/internos/eventos",
            ["KEYCLOAK_URL"] = "http://keycloak.prueba",
            ["KEYCLOAK_REALM"] = "ascenso",
            ["Hangfire:Habilitado"] = "false"
        };
        if (conCredenciales)
        {
            datos["DESEMBOLSOS_EVENTOS_CLIENT_ID"] = "desembolsos-eventos";
            datos["DESEMBOLSOS_EVENTOS_CLIENT_SECRET"] = "secreto-eventos";
        }
        return new ConfigurationBuilder().AddInMemoryCollection(datos).Build();
    }

    [Fact]
    public async Task AlcanceDeProgramasHttp_ConCredencialesIdentidad_EnviaBearer()
    {
        var usuario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var autorizacion = new RegistroDeSolicitudes(_ => Json(HttpStatusCode.OK,
            new { usuarioId = usuario, activo = true, programas = new[] { programa } }));
        var keycloak = new RegistroDeSolicitudes(_ => TokenDeServicio());
        var config = ConfiguracionInfraestructura();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton(config);
        servicios.AgregarInfraestructura(config, esDesarrollo: true);
        servicios.AddHttpClient<IAlcanceDeProgramas, AlcanceDeProgramasHttp>()
            .ConfigurePrimaryHttpMessageHandler(() => autorizacion);
        servicios.AddHttpClient(ProveedorDeTokenDeServicio.NombreCliente)
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        using var proveedor = servicios.BuildServiceProvider();

        var alcance = proveedor.GetRequiredService<IAlcanceDeProgramas>();
        var programas = await alcance.Obtener(usuario, default);

        programas.Should().Contain(programa);
        autorizacion.Solicitudes.Should().ContainSingle();
        autorizacion.Solicitudes[0].Autorizacion.Should().Be("Bearer token-m2m");
        autorizacion.Solicitudes[0].Ruta.Should().Contain($"/internos/autorizacion/contexto/{usuario}");
        keycloak.Solicitudes.Should().ContainSingle();
        keycloak.Solicitudes[0].Cuerpo.Should().Contain("client_id=desembolsos-identidad");
    }

    [Fact]
    public async Task AlcanceDeProgramasHttp_SinCredencialesM2M_EnviaSinCabecera()
    {
        var usuario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var autorizacion = new RegistroDeSolicitudes(_ => Json(HttpStatusCode.OK,
            new { usuarioId = usuario, activo = true, programas = new[] { programa } }));
        var keycloak = new RegistroDeSolicitudes(_ => TokenDeServicio());
        var config = ConfiguracionInfraestructura(conCredenciales: false);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton(config);
        servicios.AgregarInfraestructura(config, esDesarrollo: true);
        servicios.AddHttpClient<IAlcanceDeProgramas, AlcanceDeProgramasHttp>()
            .ConfigurePrimaryHttpMessageHandler(() => autorizacion);
        servicios.AddHttpClient(ProveedorDeTokenDeServicio.NombreCliente)
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        using var proveedor = servicios.BuildServiceProvider();

        var alcance = proveedor.GetRequiredService<IAlcanceDeProgramas>();
        var programas = await alcance.Obtener(usuario, default);

        programas.Should().Contain(programa);
        autorizacion.Solicitudes.Should().ContainSingle();
        autorizacion.Solicitudes[0].Autorizacion.Should().BeNull();
        keycloak.Solicitudes.Should().BeEmpty();
    }

    [Fact]
    public async Task AlcanceDeAlertasHttp_ConCredencialesIdentidad_EnviaBearer()
    {
        var usuario = UsuarioId.Nuevo();
        var autorizacion = new RegistroDeSolicitudes(_ => Json(HttpStatusCode.OK,
            new { usuarioId = usuario.Valor, activo = true, tipo = "Coordinador", programas = Array.Empty<Guid>(), alcance = "Todos" }));
        var keycloak = new RegistroDeSolicitudes(_ => TokenDeServicio());
        var config = ConfiguracionRevisiones();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton(config);
        servicios.AgregarTrabajosDeRevision(config, esDesarrollo: true);
        servicios.AddHttpClient<IAlcanceDeAlertasDeRevision, AlcanceDeAlertasHttp>()
            .ConfigurePrimaryHttpMessageHandler(() => autorizacion);
        servicios.AddHttpClient(ProveedorDeTokenDeServicio.NombreCliente)
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        using var proveedor = servicios.BuildServiceProvider();

        var alcance = (IAlcanceDeAlertasGlobal)proveedor.GetRequiredService<IAlcanceDeAlertasDeRevision>();
        var resultado = await alcance.ObtenerAlcance(usuario, default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Todos.Should().BeTrue();
        autorizacion.Solicitudes.Should().ContainSingle();
        autorizacion.Solicitudes[0].Autorizacion.Should().Be("Bearer token-m2m");
        autorizacion.Solicitudes[0].Ruta.Should().Contain($"/internos/autorizacion/contexto/{usuario.Valor}");
        keycloak.Solicitudes.Should().ContainSingle();
        keycloak.Solicitudes[0].Cuerpo.Should().Contain("client_id=desembolsos-identidad");
    }

    [Fact]
    public async Task AlcanceDeAlertasHttp_SinCredencialesM2M_EnviaSinCabecera()
    {
        var usuario = UsuarioId.Nuevo();
        var autorizacion = new RegistroDeSolicitudes(_ => Json(HttpStatusCode.OK,
            new { usuarioId = usuario.Valor, activo = true, tipo = "Coordinador", programas = Array.Empty<Guid>(), alcance = "Todos" }));
        var keycloak = new RegistroDeSolicitudes(_ => TokenDeServicio());
        var config = ConfiguracionRevisiones(conCredenciales: false);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton(config);
        servicios.AgregarTrabajosDeRevision(config, esDesarrollo: true);
        servicios.AddHttpClient<IAlcanceDeAlertasDeRevision, AlcanceDeAlertasHttp>()
            .ConfigurePrimaryHttpMessageHandler(() => autorizacion);
        servicios.AddHttpClient(ProveedorDeTokenDeServicio.NombreCliente)
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        using var proveedor = servicios.BuildServiceProvider();

        var alcance = (IAlcanceDeAlertasGlobal)proveedor.GetRequiredService<IAlcanceDeAlertasDeRevision>();
        var resultado = await alcance.ObtenerAlcance(usuario, default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Todos.Should().BeTrue();
        autorizacion.Solicitudes.Should().ContainSingle();
        autorizacion.Solicitudes[0].Autorizacion.Should().BeNull();
        keycloak.Solicitudes.Should().BeEmpty();
    }

    [Fact]
    public async Task PublicadorDeIntegracionHttp_ConCredencialesEventos_EnviaBearer()
    {
        var receptor = new RegistroDeSolicitudes(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var keycloak = new RegistroDeSolicitudes(_ => TokenDeServicio());
        var config = ConfiguracionMensajeria();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton(config);
        servicios.AgregarMensajeria(config, "sin-base");
        servicios.AddHttpClient(nameof(PublicadorDeIntegracionHttp))
            .ConfigurePrimaryHttpMessageHandler(() => receptor);
        servicios.AddHttpClient(ProveedorDeTokenDeServicio.NombreCliente)
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>();
        await publicador.Publicar(new OutboxFila
        {
            Id = Guid.NewGuid(),
            TipoEvento = "DatosDePagoRegistrados",
            PayloadJson = "{\"ultimosCuatro\":\"1234\"}",
            CreadoEn = DateTimeOffset.UtcNow
        });

        receptor.Solicitudes.Should().ContainSingle();
        receptor.Solicitudes[0].Autorizacion.Should().Be("Bearer token-m2m");
        receptor.Solicitudes[0].Cuerpo.Should().Contain("DatosDePagoRegistrados");
        keycloak.Solicitudes.Should().ContainSingle();
        keycloak.Solicitudes[0].Cuerpo.Should().Contain("client_id=desembolsos-eventos");
    }

    [Fact]
    public async Task PublicadorDeIntegracionHttp_SinCredencialesM2M_EnviaSinCabecera()
    {
        var receptor = new RegistroDeSolicitudes(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var keycloak = new RegistroDeSolicitudes(_ => TokenDeServicio());
        var config = ConfiguracionMensajeria(conCredenciales: false);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton(config);
        servicios.AgregarMensajeria(config, "sin-base");
        servicios.AddHttpClient(nameof(PublicadorDeIntegracionHttp))
            .ConfigurePrimaryHttpMessageHandler(() => receptor);
        servicios.AddHttpClient(ProveedorDeTokenDeServicio.NombreCliente)
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        var publicador = alcance.ServiceProvider.GetRequiredService<IPublicadorDeIntegracion>();
        await publicador.Publicar(new OutboxFila
        {
            Id = Guid.NewGuid(),
            TipoEvento = "DatosDePagoRegistrados",
            PayloadJson = "{\"ultimosCuatro\":\"1234\"}",
            CreadoEn = DateTimeOffset.UtcNow
        });

        receptor.Solicitudes.Should().ContainSingle();
        receptor.Solicitudes[0].Autorizacion.Should().BeNull();
        receptor.Solicitudes[0].Cuerpo.Should().Contain("DatosDePagoRegistrados");
        keycloak.Solicitudes.Should().BeEmpty();
    }
}

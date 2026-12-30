using System.Net;
using System.Text;
using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Adaptadores;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Postulaciones.Integration.Tests.Infraestructura;

public sealed class AutorizacionTests
{
    private sealed class Manejador(
        Func<HttpRequestMessage, HttpResponseMessage> responder) : HttpMessageHandler
    {
        public int Llamadas { get; private set; }
        public List<Uri> Urls { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Llamadas++;
            Urls.Add(request.RequestUri!);
            return Task.FromResult(responder(request));
        }
    }

    private static HttpResponseMessage Json(string contenido, HttpStatusCode estado = HttpStatusCode.OK) =>
        new(estado) { Content = new StringContent(contenido, Encoding.UTF8, "application/json") };

    [Fact]
    public async Task AutorizacionHttp_se_resuelve_con_el_cliente_tipado_registrado_en_infraestructura()
    {
        var programa = Guid.NewGuid();
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postulaciones"] = "Host=localhost;Database=pruebas",
            ["AREA7_AUTORIZACION_URL"] = "http://administracion/"
        }).Build();
        var manejador = new Manejador(_ => Json($$"""
            {"activo":true,"tipo":"Coordinador","permisos":["PublicarConvocatorias"],
             "alcance":"Programas","programas":["{{programa}}"]}
            """));
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AddInfrastructure(configuracion, permitirClaveDeCifradoEfimera: true);
        servicios.AddHttpClient(nameof(IAutorizacion)).ConfigurePrimaryHttpMessageHandler(() => manejador);
        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        var autorizacion = alcance.ServiceProvider.GetRequiredService<IAutorizacion>();
        var resultado = await autorizacion.ObtenerAsync(Guid.NewGuid(), "Coordinador");

        resultado.EsExitoso.Should().BeTrue();
        resultado.Valor.CubrePrograma(programa).Should().BeTrue();
        resultado.Valor.Tiene(PermisosDePostulaciones.PublicarConvocatorias).Should().BeTrue();
        manejador.Llamadas.Should().Be(1);
    }

    [Fact]
    public async Task AutorizacionHttp_mapea_el_contexto_y_consulta_sin_cache_en_cada_operacion()
    {
        var programa = Guid.NewGuid();
        var manejador = new Manejador(_ => Json($$"""
            {
              "usuarioId": "{{Guid.NewGuid()}}",
              "clase": "Interno",
              "activo": true,
              "tipo": "Coordinador",
              "requiereSegundoFactor": true,
              "permisos": ["VerDatosSocioeconomicos", "DeclararConflictoDeInteres"],
              "alcance": "Programas",
              "programas": ["{{programa}}"],
              "personasConConflicto": [],
              "postulantesComoAlterno": []
            }
            """));
        var http = new HttpClient(manejador) { BaseAddress = new Uri("http://administracion/") };
        var autorizacion = new AutorizacionHttp(http);
        var usuario = Guid.NewGuid();

        var primera = await autorizacion.ObtenerAsync(usuario, "Coordinador");
        var segunda = await autorizacion.ObtenerAsync(usuario, "Coordinador");

        primera.EsExitoso.Should().BeTrue();
        primera.Valor.Activo.Should().BeTrue();
        primera.Valor.Tipo.Should().Be("Coordinador");
        primera.Valor.Tiene(PermisosDePostulaciones.VerDatosSocioeconomicos).Should().BeTrue();
        primera.Valor.AlcanceTodos.Should().BeFalse();
        primera.Valor.CubrePrograma(programa).Should().BeTrue();
        segunda.EsExitoso.Should().BeTrue();
        manejador.Llamadas.Should().Be(2);
        manejador.Urls[0].AbsolutePath.Should().Be($"/internos/autorizacion/contexto/{usuario}");
        manejador.Urls[0].Query.Should().Contain("roles=Coordinador");
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    public async Task AutorizacionHttp_falla_cerrado_con_503(HttpStatusCode estado)
    {
        var manejador = new Manejador(_ => Json("{}", estado));
        var http = new HttpClient(manejador) { BaseAddress = new Uri("http://administracion/") };
        var autorizacion = new AutorizacionHttp(http);

        var resultado = await autorizacion.ObtenerAsync(Guid.NewGuid(), "Coordinador");

        resultado.EsFallido.Should().BeTrue();
        resultado.Error.Tipo.Should().Be(TipoDeError.ServicioNoDisponible);
        resultado.Error.Codigo.Should().Be("Area7.AutorizacionNoDisponible");
    }

    [Fact]
    public async Task AutorizacionSimulada_deriva_permisos_del_rol_y_programas_del_jwt()
    {
        var programa = Guid.NewGuid();
        var contexto = new DefaultHttpContext();
        contexto.Request.Headers["x"] = "1";
        contexto.User = new System.Security.Claims.ClaimsPrincipal(new System.Security.Claims.ClaimsIdentity(
            new[]
            {
                new System.Security.Claims.Claim("realm_access", "{}"),
                new System.Security.Claims.Claim("programas_autorizados", programa.ToString())
            }, "prueba"));
        var accesor = new HttpContextAccessor { HttpContext = contexto };
        var simulada = new AutorizacionSimulada(accesor);

        var coordinador = await simulada.ObtenerAsync(Guid.NewGuid(), "Coordinador");
        var direccion = await simulada.ObtenerAsync(Guid.NewGuid(), "Direccion");
        var financiero = await simulada.ObtenerAsync(Guid.NewGuid(), "AdministradorFinanciero");
        var comite = await simulada.ObtenerAsync(Guid.NewGuid(), "MiembroDelComite");

        coordinador.Valor.Permisos.Should().Contain(new[]
        {
            PermisosDePostulaciones.VerificarPostulaciones, PermisosDePostulaciones.AnularResultadoNoElegible,
            PermisosDePostulaciones.PublicarConvocatorias, PermisosDePostulaciones.VerDatosSocioeconomicos,
            PermisosDePostulaciones.DeclararConflictoDeInteres
        });
        coordinador.Valor.Programas.Should().Contain(programa);
        direccion.Valor.AlcanceTodos.Should().BeTrue();
        direccion.Valor.Tiene(PermisosDePostulaciones.VerDatosSocioeconomicos).Should().BeFalse();
        financiero.Valor.AlcanceTodos.Should().BeTrue();
        financiero.Valor.Tiene(PermisosDePostulaciones.VerDatosSocioeconomicos).Should().BeFalse();
        comite.Valor.Permisos.Should().BeEquivalentTo(new[] { "EvaluarPostulaciones", PermisosDePostulaciones.VerDatosSocioeconomicos });
    }

    [Fact]
    public async Task AutorizacionSimulada_respeta_override_y_AutorizacionNoDisponible_devuelve_503()
    {
        var simulada = new AutorizacionSimulada();
        var usuario = Guid.NewGuid();
        simulada.Configurar(usuario, new ContextoDeAutorizacion(
            false, "Auditor", new HashSet<string>(), false, new HashSet<Guid>()));

        var overrideResultado = await simulada.ObtenerAsync(usuario, "Coordinador");
        overrideResultado.Valor.Activo.Should().BeFalse();

        var noDisponible = await new AutorizacionNoDisponible().ObtenerAsync(Guid.NewGuid(), "Coordinador");
        noDisponible.EsFallido.Should().BeTrue();
        noDisponible.Error.Tipo.Should().Be(TipoDeError.ServicioNoDisponible);
    }
}

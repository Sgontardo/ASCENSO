using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.GestionDeBecas.Application;
using Ascenso.GestionDeBecas.Application.CicloDeVida;
using Ascenso.GestionDeBecas.Application.LineaDeTiempo;
using Ascenso.GestionDeBecas.Application.Pausas;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure;
using Ascenso.GestionDeBecas.Infrastructure.Autorizacion;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

/// <summary>
/// RF-37 / HU-70 / HU-71 / HU-77: los 6 clientes de Gestión de Becas hacia Administración envían el JWT M2M de
/// <c>GESTION_BECAS_IDENTIDAD_*</c>; el despachador del outbox envía <c>GESTION_BECAS_EVENTOS_*</c> a
/// Comunicaciones y Reportería preservando el token dedicado de <c>gestión-becas-desembolsos</c> hacia Desembolsos.
/// </summary>
[Collection(ColeccionPostgres.Nombre)]
public sealed class ManejadorDeTokenDeServicioM2MTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData("renovaciones")]
    [InlineData("pausas")]
    [InlineData("consecuencias")]
    [InlineData("suspension")]
    [InlineData("revocacion")]
    [InlineData("contexto")]
    public async Task ClientesHaciaAdministracion_ConCredencialesIdentidad_EnviaBearer(string cliente)
    {
        var sufijo = Guid.NewGuid().ToString("N");
        using var keycloak = new KeycloakFalso();
        using var administracion = new AdministracionFalsa();
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:GestionDeBecas"] =
                "Host=localhost;Database=gestion;Username=x;Password=x",
            ["Hangfire:Habilitado"] = "false",
            ["KEYCLOAK_URL"] = $"http://keycloak-{sufijo}.prueba",
            ["KEYCLOAK_REALM"] = $"ascenso-{sufijo}",
            ["GESTION_BECAS_IDENTIDAD_CLIENT_ID"] = "gestion-becas-identidad",
            ["GESTION_BECAS_IDENTIDAD_CLIENT_SECRET"] = "secreto-identidad",
            ["AREA7_AUTORIZACION_URL"] = "http://administracion.prueba",
            ["AREA7_CONFLICTOS_URL"] = "http://administracion.prueba/api"
        }).Build();

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AddGestionDeBecasApplication();
        servicios.AddGestionDeBecasInfrastructure(configuracion);
        servicios.AddHttpClient(ManejadorDeTokenDeServicio.NombreClienteToken)
            .ConfigurePrimaryHttpMessageHandler(() => keycloak);
        switch (cliente)
        {
            case "renovaciones":
                servicios.AddHttpClient<IAccesoRenovaciones, AccesoARenovacionesHttp>()
                    .ConfigurePrimaryHttpMessageHandler(() => administracion);
                break;
            case "pausas":
                servicios.AddHttpClient<IAccesoAPausas, AccesoAPausasHttp>()
                    .ConfigurePrimaryHttpMessageHandler(() => administracion);
                break;
            case "consecuencias":
                servicios.AddHttpClient<IAccesoConsecuencias, ConflictosDeInteresHttp>()
                    .ConfigurePrimaryHttpMessageHandler(() => administracion);
                break;
            case "suspension":
                servicios.AddHttpClient<IAutorizacionDeSuspension, AutorizacionDeSuspensionHttp>()
                    .ConfigurePrimaryHttpMessageHandler(() => administracion);
                break;
            case "revocacion":
                servicios.AddHttpClient<IAutorizacionDeRevocacion, AutorizacionDeRevocacionHttp>()
                    .ConfigurePrimaryHttpMessageHandler(() => administracion);
                break;
            case "contexto":
                servicios.AddHttpClient<IContextoDePersonal, ContextoDePersonalHttp>()
                    .ConfigurePrimaryHttpMessageHandler(() => administracion);
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(cliente));
        }

        using var proveedor = servicios.BuildServiceProvider();
        using var alcance = proveedor.CreateScope();
        var actor = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var persona = Guid.NewGuid();
        var resultado = cliente switch
        {
            "renovaciones" => await alcance.ServiceProvider.GetRequiredService<IAccesoRenovaciones>()
                .VerificarAsync(actor, programa, persona, default),
            "pausas" => await alcance.ServiceProvider.GetRequiredService<IAccesoAPausas>()
                .VerificarAsync(actor, programa, persona, default),
            "consecuencias" => await alcance.ServiceProvider.GetRequiredService<IAccesoConsecuencias>()
                .Conflicto(actor, persona, default) is { EsExito: true }
                ? Ascenso.GestionDeBecas.Domain.Comun.Result.Exito()
                : Ascenso.GestionDeBecas.Domain.Comun.Error.AccesoDenegado,
            "suspension" => await alcance.ServiceProvider.GetRequiredService<IAutorizacionDeSuspension>()
                .VerificarAsync(actor, programa, persona, default),
            "revocacion" => await alcance.ServiceProvider.GetRequiredService<IAutorizacionDeRevocacion>()
                .VerificarAsync(actor, programa, persona, default),
            "contexto" => (await alcance.ServiceProvider.GetRequiredService<IContextoDePersonal>()
                .Obtener(actor, "Coordinador", default)) is { EsExito: true }
                ? Ascenso.GestionDeBecas.Domain.Comun.Result.Exito()
                : Ascenso.GestionDeBecas.Domain.Comun.Error.AccesoDenegado,
            _ => throw new ArgumentOutOfRangeException(nameof(cliente))
        };

        resultado.EsExito.Should().BeTrue();
        administracion.Autorizaciones.Should().ContainSingle().Which.Should().Be("Bearer token-gestion-becas-identidad");
        keycloak.Formularios.Should().ContainSingle()
            .Which.Should().Contain("grant_type=client_credentials")
            .And.Contain("client_id=gestion-becas-identidad")
            .And.Contain("client_secret=secreto-identidad");
    }

    [Fact]
    public async Task DespachadorDeOutbox_ConCredencialesEventos_EnviaBearerYPreservaTokenDesembolsos()
    {
        var sufijo = Guid.NewGuid().ToString("N");
        var realm = $"ascenso-{sufijo}";
        using var keycloak = new KeycloakFalso();
        using var outbox = new DestinoDeOutboxFalso();
        await using var baseDatos = await postgres.CrearBaseMigradaAsync(
            sobrescribirServicios: services =>
            {
                services.AddHttpClient(DespachadorDeOutbox.NombreHttpClient)
                    .ConfigurePrimaryHttpMessageHandler(() => outbox);
                services.AddHttpClient(ManejadorDeTokenDeServicio.NombreClienteToken)
                    .ConfigurePrimaryHttpMessageHandler(() => keycloak);
            },
            configuracionExtra: new Dictionary<string, string?>
            {
                ["KEYCLOAK_URL"] = "http://keycloak.test",
                ["KEYCLOAK_REALM"] = realm,
                ["GESTION_BECAS_EVENTOS_CLIENT_ID"] = "gestion-becas-eventos",
                ["GESTION_BECAS_EVENTOS_CLIENT_SECRET"] = "secreto-eventos",
                ["GESTION_BECAS_DESEMBOLSOS_CLIENT_ID"] = "gestion-becas-desembolsos",
                ["GESTION_BECAS_DESEMBOLSOS_CLIENT_SECRET"] = "secreto-desembolsos",
                ["GESTION_BECAS_DESEMBOLSOS_EVENTOS_URL"] = "http://desembolsos:8080/internos/eventos",
                ["EVENTOS_DESTINOS"] =
                    "http://comunicaciones:8080/internos/eventos;http://reporteria:8080/internos/eventos;http://desembolsos:8080/internos/eventos"
            });

        await using (var alcance = baseDatos.CrearScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            db.OutboxMensajes.Add(new OutboxMensajeFila
            {
                Id = Guid.NewGuid(),
                Tipo = "BecaConcluida",
                Origen = TraductorDeEventosDeOutbox.OrigenDelServicio,
                Contenido = """{"becaId":"11111111-1111-1111-1111-111111111111"}""",
                OcurridoEn = DateTimeOffset.UtcNow,
                CreadoEn = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        await using (var alcance = baseDatos.CrearScope())
        {
            var enviados = await alcance.ServiceProvider.GetRequiredService<DespachadorDeOutbox>()
                .DespacharPendientesAsync();
            enviados.Should().Be(1);
        }

        outbox.Entregas.Should().HaveCount(3);
        outbox.Entregas.Where(e => e.Host is "comunicaciones" or "reporteria")
            .Should().OnlyContain(e => e.Autorizacion == "Bearer token-gestion-becas-eventos");
        outbox.Entregas.Single(e => e.Host == "desembolsos").Autorizacion
            .Should().Be("Bearer token-gestion-becas-desembolsos");
    }

    private sealed class KeycloakFalso : HttpMessageHandler
    {
        public List<string> Formularios { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var formulario = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
            Formularios.Add(formulario);
            var clientId = Parametro(formulario, "client_id");
            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { access_token = $"token-{clientId}", expires_in = 300 })
            };
        }
    }

    private sealed class AdministracionFalsa : HttpMessageHandler
    {
        public List<string?> Autorizaciones { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            Autorizaciones.Add(request.Headers.Authorization?.ToString());
            var ruta = request.RequestUri!.AbsolutePath;
            if (ruta.EndsWith("/conflictos-de-interes", StringComparison.Ordinal))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { tieneConflicto = false })
                });
            if (ruta.Contains("/internos/autorizacion/contexto/", StringComparison.Ordinal))
            {
                var usuario = Guid.Parse(ruta.Split('/', StringSplitOptions.RemoveEmptyEntries)[^1]);
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new
                    {
                        usuarioId = usuario, clase = "Interno", activo = true, tipo = "Coordinador",
                        alcance = "Todos", programas = Array.Empty<Guid>(),
                        personasConConflicto = Array.Empty<Guid>(), postulantesComoAlterno = Array.Empty<Guid>()
                    })
                });
            }
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { permitido = true })
            });
        }
    }

    private sealed class DestinoDeOutboxFalso : HttpMessageHandler
    {
        public List<(string Host, string? Autorizacion)> Entregas { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.RequestUri!.Host == "keycloak.test")
            {
                var formulario = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
                var clientId = Parametro(formulario, "client_id");
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { access_token = $"token-{clientId}", expires_in = 300 })
                };
            }
            Entregas.Add((request.RequestUri.Host, request.Headers.Authorization?.ToString()));
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    private static string? Parametro(string formulario, string nombre)
    {
        foreach (var parte in formulario.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var par = parte.Split('=', 2);
            if (par.Length == 2 && Uri.UnescapeDataString(par[0]) == nombre)
                return Uri.UnescapeDataString(par[1].Replace('+', ' '));
        }
        return null;
    }
}

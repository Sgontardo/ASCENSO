using System.Net;
using System.Text;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Infrastructure.Identidad;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Integration.Tests.Identidad;

/// <summary>
/// Adaptador de Keycloak contra un servidor HTTP simulado: solo devuelve usuarios con el rol de Miembro del
/// comité evaluador y traduce el atributo de tipo a Interno o Externo (HU-14 FA-2, D-A2-08).
/// </summary>
public class DirectorioDeEvaluadoresKeycloakTests
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Luis = Guid.NewGuid();
    private static readonly Guid SinRol = Guid.NewGuid();
    private static readonly Guid Inactiva = Guid.NewGuid();

    private static readonly OpcionesKeycloak Opciones = new("http://keycloak.local", "ascenso", "evaluacion", "secreto");

    /// <summary>Servidor Keycloak simulado: responde según la ruta y guarda las solicitudes recibidas.</summary>
    private sealed class KeycloakSimulado : HttpMessageHandler
    {
        public List<HttpRequestMessage> Solicitudes { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage solicitud, CancellationToken ct)
        {
            Solicitudes.Add(solicitud);
            var ruta = solicitud.RequestUri!.AbsolutePath;

            string? json = ruta switch
            {
                "/realms/ascenso/protocol/openid-connect/token" => """{"access_token":"tok-123","expires_in":300}""",
                "/admin/realms/ascenso/roles/MiembroDelComite/users" => $$$"""
                    [
                      {"id":"{{{Ana}}}","username":"aperez","firstName":"Ana","lastName":"Pérez","email":"ana@ucab.edu.ve","enabled":true,"attributes":{"tipoDeMiembro":["Interno"]}},
                      {"id":"{{{Luis}}}","username":"lgomez","firstName":"Luis","lastName":"Gómez","email":"luis@otra.edu","enabled":true,"attributes":{"tipoDeMiembro":["externo"]}},
                      {"id":"{{{Inactiva}}}","username":"inactiva","firstName":"Ina","lastName":"Activa","enabled":false}
                    ]
                    """,
                _ when ruta == $"/admin/realms/ascenso/users/{Ana}" =>
                    $$$"""{"id":"{{{Ana}}}","username":"aperez","firstName":"Ana","lastName":"Pérez","enabled":true,"attributes":{"tipoDeMiembro":["Interno"]}}""",
                _ when ruta == $"/admin/realms/ascenso/users/{Ana}/role-mappings/realm/composite" =>
                    """[{"name":"default-roles-ascenso"},{"name":"MiembroDelComite"}]""",
                _ when ruta == $"/admin/realms/ascenso/users/{SinRol}" =>
                    $$$"""{"id":"{{{SinRol}}}","username":"sinrol","firstName":"Sin","lastName":"Rol","enabled":true}""",
                _ when ruta == $"/admin/realms/ascenso/users/{SinRol}/role-mappings/realm/composite" =>
                    """[{"name":"default-roles-ascenso"},{"name":"Coordinador"}]""",
                _ => null
            };

            return Task.FromResult(json is null
                ? new HttpResponseMessage(HttpStatusCode.NotFound)
                : new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(json, Encoding.UTF8, "application/json") });
        }
    }

    private static (DirectorioDeEvaluadoresKeycloak Directorio, KeycloakSimulado Servidor) Crear()
    {
        var servidor = new KeycloakSimulado();
        return (new DirectorioDeEvaluadoresKeycloak(new HttpClient(servidor), Opciones), servidor);
    }

    [Fact]
    public async Task Buscar_DevuelveSoloUsuariosActivosDelRol_ConSuTipo()
    {
        var (directorio, _) = Crear();

        var encontrados = await directorio.Buscar("");

        encontrados.Should().HaveCount(2);
        encontrados.Should().ContainSingle(c => c.UsuarioId == new UsuarioId(Ana) && c.Nombre == "Ana Pérez" && c.Tipo == TipoDeMiembro.Interno);
        encontrados.Should().ContainSingle(c => c.UsuarioId == new UsuarioId(Luis) && c.Tipo == TipoDeMiembro.Externo);
    }

    [Fact]
    public async Task Buscar_FiltraPorNombreOCorreo()
    {
        var (directorio, _) = Crear();

        (await directorio.Buscar("gómez")).Should().ContainSingle().Which.Nombre.Should().Be("Luis Gómez");
        (await directorio.Buscar("ucab.edu")).Should().ContainSingle().Which.Nombre.Should().Be("Ana Pérez");
    }

    [Fact]
    public async Task Obtener_UsuarioConElRol_DevuelveElCandidato()
    {
        var (directorio, _) = Crear();

        var candidato = await directorio.Obtener(new UsuarioId(Ana));

        candidato.Should().Be(new MiembroCandidato(new UsuarioId(Ana), "Ana Pérez", TipoDeMiembro.Interno));
    }

    [Fact]
    public async Task FA_2_Obtener_UsuarioSinElRol_DevuelveNull()
    {
        var (directorio, _) = Crear();

        (await directorio.Obtener(new UsuarioId(SinRol))).Should().BeNull();
    }

    [Fact]
    public async Task Obtener_UsuarioInexistente_DevuelveNull()
    {
        var (directorio, _) = Crear();

        (await directorio.Obtener(UsuarioId.Nuevo())).Should().BeNull();
    }

    [Fact]
    public async Task UsaUnTokenDeCuentaDeServicio_YLoReutiliza()
    {
        var (directorio, servidor) = Crear();

        await directorio.Buscar("");
        await directorio.Obtener(new UsuarioId(Ana));

        servidor.Solicitudes.Count(s => s.RequestUri!.AbsolutePath.EndsWith("/token")).Should().Be(1);
        servidor.Solicitudes.Where(s => s.RequestUri!.AbsolutePath.StartsWith("/admin/"))
            .Should().OnlyContain(s => s.Headers.Authorization!.Parameter == "tok-123");
    }
}

public class DirectorioDeEvaluadoresSimuladoTests
{
    [Fact]
    public async Task SeConfiguraDesdeAppsettings_YSoloConoceASusEvaluadores()
    {
        var id = Guid.NewGuid();
        var configuracion = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DirectorioSimulado:Evaluadores:0:Id"] = id.ToString(),
            ["DirectorioSimulado:Evaluadores:0:Nombre"] = "Marta Ríos",
            ["DirectorioSimulado:Evaluadores:0:Tipo"] = "Externo"
        }).Build();

        var directorio = DirectorioDeEvaluadoresSimulado.Desde(configuracion);

        (await directorio.Obtener(new UsuarioId(id)))!.Tipo.Should().Be(TipoDeMiembro.Externo);
        (await directorio.Obtener(UsuarioId.Nuevo())).Should().BeNull();
        (await directorio.Buscar("marta")).Should().ContainSingle();
    }
}

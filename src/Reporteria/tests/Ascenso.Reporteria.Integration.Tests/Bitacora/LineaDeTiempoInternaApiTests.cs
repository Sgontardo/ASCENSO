using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Reporteria.Infrastructure.Mensajeria;
using Ascenso.Reporteria.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Integration.Tests.Bitacora;

/// <summary>
/// HU-61 / contrato D8: GET /internos/becas/{becaId}/linea-de-tiempo con JWT M2M, filtro exacto por becaId,
/// orden cronológico y sin datos, justificación ni nombre del actor (RD-25).
/// </summary>
public sealed class LineaDeTiempoInternaApiTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public LineaDeTiempoInternaApiTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Obtener_BecaConRegistrosPorEntidadYPorDatos_DevuelveOrdenadosSinCamposSensibles()
    {
        var beca = Guid.NewGuid();
        var otra = Guid.NewGuid();
        var t1 = new DateTimeOffset(2027, 1, 10, 12, 0, 0, TimeSpan.Zero);
        var t2 = new DateTimeOffset(2027, 1, 11, 12, 0, 0, TimeSpan.Zero);
        var r1 = Guid.NewGuid();
        var r2 = Guid.NewGuid();
        var r3 = Guid.NewGuid();
        var r4 = Guid.NewGuid();
        var actor = Guid.NewGuid();

        await PublicarRegistro(r1, new
        {
            registroId = r1, accion = "BecaActivada", ocurridoEn = t1,
            actor = new { tipo = "Usuario", usuarioId = actor, nombre = "Ana Secreta", rol = "Coordinador" },
            entidad = new { tipo = "Beca", id = beca.ToString() },
            justificacion = "Texto privado de justificación",
            datos = new
            {
                becaId = beca, periodo = "2027-1", promedio = 18.5m, obtenido = 17m,
                cuenta = "01020000111234564821"
            }
        });
        await PublicarRegistro(r2, new
        {
            registroId = r2, accion = "PausaAprobada", ocurridoEn = t1,
            actor = new { tipo = "Usuario", usuarioId = Guid.NewGuid(), nombre = "Luis Secreto", rol = "Direccion" },
            entidad = new { tipo = "Beca", id = "otra-entidad" },
            justificacion = "Otra interna",
            datos = new { becaId = new { valor = beca.ToString() }, periodo = "2027-1" }
        });
        await PublicarRegistro(r3, new
        {
            registroId = r3, accion = "EventoAjeno", ocurridoEn = t1.AddMinutes(10),
            actor = new { tipo = "Usuario", usuarioId = Guid.NewGuid(), nombre = "Ajeno", rol = "Coordinador" },
            entidad = new { tipo = "Beca", id = otra.ToString() },
            datos = new { becaId = otra, nota = beca.ToString() }
        });
        await PublicarRegistro(r4, new
        {
            registroId = r4, accion = "BecaConcluida", ocurridoEn = t2,
            actor = new { tipo = "Sistema", nombre = "Cierre", rol = "Sistema" },
            entidad = new { tipo = "Beca", id = "otra-entidad-2" },
            datos = new { BecaId = beca.ToString(), Periodo = "" }
        });

        var respuesta = await _api.ClienteDe("Integracion", Guid.NewGuid(), conSegundoFactor: false)
            .GetAsync($"internos/becas/{beca}/linea-de-tiempo");
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var crudo = await respuesta.Content.ReadAsStringAsync();
        using var documento = JsonDocument.Parse(crudo);
        var raiz = documento.RootElement;

        raiz.GetProperty("becaId").GetGuid().Should().Be(beca);
        raiz.GetProperty("completa").GetBoolean().Should().BeTrue();
        var registros = raiz.GetProperty("registros").EnumerateArray().ToList();
        registros.Select(r => r.GetProperty("accion").GetString()).Should().Equal("BecaActivada", "PausaAprobada", "BecaConcluida");
        registros.Select(r => r.GetProperty("registroId").GetGuid()).Should().Equal(r1, r2, r4);
        registros.Should().OnlyContain(r => r.GetProperty("becaId").GetGuid() == beca);
        registros[0].GetProperty("periodo").GetString().Should().Be("2027-1");
        registros[0].GetProperty("actorUsuarioId").GetGuid().Should().Be(actor);
        registros[0].GetProperty("actorRol").GetString().Should().Be("Coordinador");
        registros[1].GetProperty("periodo").GetString().Should().Be("2027-1");
        registros[2].GetProperty("periodo").ValueKind.Should().Be(JsonValueKind.Null);
        registros.Should().OnlyContain(r => r.GetProperty("eventoId").GetGuid() != Guid.Empty);
        crudo.Should().NotContain("Texto privado").And.NotContain("Otra interna")
            .And.NotContain("Ana Secreta").And.NotContain("Luis Secreto")
            .And.NotContain("18.5").And.NotContain("01020000111234564821");
        crudo.Should().NotContain("\"datos\"").And.NotContain("\"justificacion\"").And.NotContain("\"actorNombre\"");
    }

    [Fact]
    public async Task Obtener_BecaSinRegistros_DevuelveListaVacia()
    {
        var respuesta = await _api.ClienteDe("Integracion", Guid.NewGuid(), conSegundoFactor: false)
            .GetAsync($"internos/becas/{Guid.NewGuid()}/linea-de-tiempo");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("completa").GetBoolean().Should().BeTrue();
        documento.RootElement.GetProperty("registros").GetArrayLength().Should().Be(0);
    }

    [Fact]
    public async Task Obtener_GuidEmpty_Devuelve400()
    {
        var respuesta = await _api.ClienteDe("Integracion", Guid.NewGuid(), conSegundoFactor: false)
            .GetAsync($"internos/becas/{Guid.Empty}/linea-de-tiempo");

        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain("Validacion.BecaIdInvalido");
    }

    [Fact]
    public async Task Obtener_SinJwt_Devuelve401()
    {
        var respuesta = await _api.CreateClient().GetAsync($"internos/becas/{Guid.NewGuid()}/linea-de-tiempo");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Obtener_RolHumano_Devuelve403()
    {
        var respuesta = await _api.ClienteDe("Direccion", Guid.NewGuid())
            .GetAsync($"internos/becas/{Guid.NewGuid()}/linea-de-tiempo");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Obtener_AzpDistintoAlPermitido_Devuelve403()
    {
        using var host = HostConD8("gestion-becas-d8");
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(new[] { "Integracion" }, Guid.NewGuid(), conSegundoFactor: false, azp: "otro-cliente"));

        var respuesta = await cliente.GetAsync($"internos/becas/{Guid.NewGuid()}/linea-de-tiempo");

        respuesta.StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Obtener_AzpPermitido_Devuelve200()
    {
        using var host = HostConD8("gestion-becas-d8");
        using var cliente = host.CreateClient();
        cliente.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer",
            ApiDePrueba.Token(new[] { "Integracion" }, Guid.NewGuid(), conSegundoFactor: false, azp: "Gestion-Becas-D8"));
        var beca = Guid.NewGuid();
        var registroId = Guid.NewGuid();
        await PublicarRegistro(registroId, new
        {
            registroId, accion = "BecaActivada", ocurridoEn = DateTimeOffset.UtcNow,
            actor = new { tipo = "Sistema", nombre = "Proceso", rol = "Sistema" },
            entidad = new { tipo = "Beca", id = beca.ToString() },
            datos = new { becaId = beca }
        });

        var respuesta = await cliente.GetAsync($"internos/becas/{beca}/linea-de-tiempo");

        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
    }

    private Microsoft.AspNetCore.Mvc.Testing.WebApplicationFactory<Program> HostConD8(string clienteId) =>
        _api.WithWebHostBuilder(builder => builder.UseSetting("REPORTERIA_D8_CLIENT_ID", clienteId));

    private async Task PublicarRegistro(Guid eventoId, object contenido)
    {
        var respuesta = await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos",
            BitacoraDeAuditoriaTests.Sobre(eventoId, contenido));
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        while (await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes() > 0) { }
    }
}

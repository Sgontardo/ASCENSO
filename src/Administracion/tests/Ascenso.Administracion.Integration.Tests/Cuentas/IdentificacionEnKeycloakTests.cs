using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Cuentas;

/// <summary>
/// Propagación del atributo <c>identificacion</c> a Keycloak desde los eventos de perfil de Postulaciones
/// (HU-40, HU-41, HU-73; contrato §4): sobre común y legado, preservación de <c>becarioId</c>, idempotencia por
/// <c>eventoId</c>, eventos históricos sin el dato y fallo de Keycloak para reintento.
/// </summary>
[Collection(ColeccionKeycloak.Nombre)]
public sealed class IdentificacionEnKeycloakTests
{
    private readonly KeycloakDePrueba _api;

    public IdentificacionEnKeycloakTests(KeycloakDePrueba api) => _api = api;

    private IProveedorDeIdentidad Proveedor => _api.Services.GetRequiredService<IProveedorDeIdentidad>();

    [Fact]
    public async Task PerfilDePostulanteActualizado_EnSobreComun_PropagaIdentificacionYPreservaBecarioId()
    {
        var cuentaId = await _api.CrearPersonalEnKeycloak(Correo(), "clave12345a", "Postulante");
        var becarioId = Guid.NewGuid();
        (await Proveedor.EstablecerAtributoAsync(new UsuarioId(cuentaId), "becarioId", becarioId.ToString()))
            .EsExito.Should().BeTrue();

        var sobre = new
        {
            eventoId = Guid.NewGuid(), tipo = "PerfilDePostulanteActualizado", origen = "Ascenso.Postulaciones",
            ocurridoEn = DateTimeOffset.UtcNow, correlacion = "prueba-identificacion-comun",
            contenido = new { cuentaId, personaId = Guid.NewGuid(), identificacion = "V-12345678" }
        };
        var respuesta = await (await _api.ClienteDeServicio()).PostAsJsonAsync("internos/eventos", sobre);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        await Procesar();

        var atributos = await _api.AtributosDeUsuario(cuentaId);
        atributos.Should().ContainKey("identificacion").WhoseValue.Should().Equal("V-12345678");
        atributos.Should().ContainKey("becarioId").WhoseValue.Should().Equal(becarioId.ToString());

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        (await db.Bitacora.AsNoTracking().ToListAsync()).Should().NotContain(b => b.Datos.Contains("V-12345678"),
            "RD-25: la identificación no se registra en la bitácora");
        (await db.Outbox.AsNoTracking().ToListAsync()).Should().NotContain(o => o.Contenido.Contains("V-12345678"),
            "RD-25: la identificación no se publica en eventos");
    }

    [Fact]
    public async Task PerfilDePostulanteRegistrado_EnSobreLegadoConPascalCase_PropagaIdentificacion()
    {
        var cuentaId = await _api.CrearPersonalEnKeycloak(Correo(), "clave12345a", "Postulante");
        var sobre = new Dictionary<string, object?>
        {
            ["EventoId"] = Guid.NewGuid(),
            ["Nombre"] = "PerfilDePostulanteRegistrado",
            ["Version"] = 1,
            ["Origen"] = "Ascenso.Postulaciones",
            ["OcurridoEn"] = DateTimeOffset.UtcNow,
            ["Actor"] = cuentaId.ToString(),
            ["PersonaId"] = Guid.NewGuid().ToString(),
            ["ProgramaId"] = Guid.NewGuid().ToString(),
            ["Datos"] = new Dictionary<string, object?>
            {
                ["EventoId"] = Guid.NewGuid(),
                ["PostulanteId"] = Guid.NewGuid().ToString(),
                ["CuentaId"] = cuentaId.ToString(),
                ["Identificacion"] = "E-87654321",
                ["OcurridoEn"] = DateTimeOffset.UtcNow
            }
        };
        var respuesta = await (await _api.ClienteDeServicio()).PostAsJsonAsync("internos/eventos", sobre);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        await Procesar();

        var atributos = await _api.AtributosDeUsuario(cuentaId);
        atributos.Should().ContainKey("identificacion").WhoseValue.Should().Equal("E-87654321");
    }

    [Fact]
    public async Task SobreLegadoConActorEnElSobre_UsaElActorComoCuenta()
    {
        var cuentaId = await _api.CrearPersonalEnKeycloak(Correo(), "clave12345a", "Postulante");
        var sobre = new Dictionary<string, object?>
        {
            ["EventoId"] = Guid.NewGuid(),
            ["Nombre"] = "PerfilDePostulanteActualizado",
            ["Version"] = 1,
            ["Origen"] = "Ascenso.Postulaciones",
            ["OcurridoEn"] = DateTimeOffset.UtcNow,
            ["Actor"] = cuentaId.ToString(),
            ["Datos"] = new Dictionary<string, object?>
            {
                ["Identificacion"] = "P-11223344",
                ["CamposCambiados"] = new[] { "Identificacion" }
            }
        };
        var respuesta = await (await _api.ClienteDeServicio()).PostAsJsonAsync("internos/eventos", sobre);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        await Procesar();

        var atributos = await _api.AtributosDeUsuario(cuentaId);
        atributos.Should().ContainKey("identificacion").WhoseValue.Should().Equal("P-11223344");
    }

    [Fact]
    public async Task PerfilDePostulanteActualizado_ConTipoYNumero_ComponeLaIdentificacion()
    {
        var cuentaId = await _api.CrearPersonalEnKeycloak(Correo(), "clave12345a", "Postulante");
        var sobre = new
        {
            eventoId = Guid.NewGuid(), tipo = "PerfilDePostulanteActualizado", origen = "Ascenso.Postulaciones",
            ocurridoEn = DateTimeOffset.UtcNow, correlacion = "prueba-identificacion-compuesta",
            contenido = new { cuentaId, personaId = Guid.NewGuid(), tipoIdentificacion = "V", numeroIdentificacion = "55555555" }
        };
        var respuesta = await (await _api.ClienteDeServicio()).PostAsJsonAsync("internos/eventos", sobre);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        await Procesar();

        var atributos = await _api.AtributosDeUsuario(cuentaId);
        atributos.Should().ContainKey("identificacion").WhoseValue.Should().Equal("V-55555555");
    }

    [Fact]
    public async Task ReenvioDelMismoEventoId_EsIdempotenteYNoVuelveAEscribirEnKeycloak()
    {
        var cuentaId = await _api.CrearPersonalEnKeycloak(Correo(), "clave12345a", "Postulante");
        var eventoId = Guid.NewGuid();
        var sobre = new
        {
            eventoId, tipo = "PerfilDePostulanteActualizado", origen = "Ascenso.Postulaciones",
            ocurridoEn = DateTimeOffset.UtcNow, correlacion = "prueba-identificacion-idempotencia",
            contenido = new { cuentaId, personaId = Guid.NewGuid(), identificacion = "V-12345678" }
        };
        var cliente = await _api.ClienteDeServicio();
        (await cliente.PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        await Procesar();
        (await _api.AtributosDeUsuario(cuentaId))["identificacion"].Should().Equal("V-12345678");

        // Se cambia el valor en Keycloak: si el reenvío volviera a procesarse, lo sobrescribiría.
        (await Proveedor.EstablecerAtributoAsync(new UsuarioId(cuentaId), "identificacion", "X-99999999"))
            .EsExito.Should().BeTrue();

        var reenvio = await cliente.PostAsJsonAsync("internos/eventos", sobre);
        reenvio.StatusCode.Should().Be(HttpStatusCode.OK);
        using (var documento = JsonDocument.Parse(await reenvio.Content.ReadAsStringAsync()))
            documento.RootElement.GetProperty("duplicado").GetBoolean().Should().BeTrue();
        await Procesar();

        (await _api.AtributosDeUsuario(cuentaId))["identificacion"].Should().Equal("X-99999999");
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        (await db.EventosRecibidos.AsNoTracking().CountAsync(e => e.EventoId == eventoId)).Should().Be(1);
    }

    [Fact]
    public async Task EventoHistoricoSinIdentificacion_NoInvocaKeycloakYNoBloqueaLaBandeja()
    {
        var cuentaId = await _api.CrearPersonalEnKeycloak(Correo(), "clave12345a", "Postulante");
        var eventoId = Guid.NewGuid();
        var sobre = new
        {
            eventoId, tipo = "PerfilDePostulanteActualizado", origen = "Ascenso.Postulaciones",
            ocurridoEn = DateTimeOffset.UtcNow, correlacion = "prueba-identificacion-historico",
            contenido = new { cuentaId, postulanteId = Guid.NewGuid(), camposCambiados = new[] { "telefono" } }
        };
        var respuesta = await (await _api.ClienteDeServicio()).PostAsJsonAsync("internos/eventos", sobre);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        await Procesar();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var recibido = await db.EventosRecibidos.AsNoTracking().SingleAsync(e => e.EventoId == eventoId);
        recibido.ProcesadoEn.Should().NotBeNull("un evento histórico sin identificación no bloquea la bandeja");
        (await _api.AtributosDeUsuario(cuentaId)).Should().NotContainKey("identificacion");
    }

    [Fact]
    public async Task SiKeycloakFalla_ElEventoQuedaPendienteParaReintento()
    {
        var cuentaInexistente = Guid.NewGuid();
        var eventoId = Guid.NewGuid();
        var sobre = new
        {
            eventoId, tipo = "PerfilDePostulanteActualizado", origen = "Ascenso.Postulaciones",
            ocurridoEn = DateTimeOffset.UtcNow, correlacion = "prueba-identificacion-reintento",
            contenido = new { cuentaId = cuentaInexistente, personaId = Guid.NewGuid(), identificacion = "V-12345678" }
        };
        var respuesta = await (await _api.ClienteDeServicio()).PostAsJsonAsync("internos/eventos", sobre);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        await Procesar();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var recibido = await db.EventosRecibidos.AsNoTracking().SingleAsync(e => e.EventoId == eventoId);
        recibido.ProcesadoEn.Should().BeNull("el fallo de integración devuelve error para que la bandeja reintente");
    }

    private static string Correo() => $"identificacion-{Guid.NewGuid():N}@prueba.test";

    private Task<int> Procesar() =>
        _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();
}

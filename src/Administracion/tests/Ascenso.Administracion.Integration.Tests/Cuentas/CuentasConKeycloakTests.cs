using System.Net;
using System.Net.Http.Json;
using Ascenso.Administracion.Application.Cuentas;
using Ascenso.Administracion.Domain.Cuentas;
using Ascenso.Administracion.Infrastructure.Cuentas;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Cuentas;

/// <summary>
/// HU-73 contra Keycloak 26 con el realm del repositorio: verificación obligatoria del correo (CA-73.1, CA-73.2),
/// enlace de 24 horas (FA-3), bloqueo tras 5 intentos (CA-73.3), recuperación (FA-5) y rol Becario en el token (CA-73.5).
/// </summary>
[Collection(ColeccionKeycloak.Nombre)]
public sealed class CuentasConKeycloakTests
{
    private const string Ruta = "api/identidad/cuentas";
    private const string Contrasena = "clave12345a";
    private readonly KeycloakDePrueba _api;

    public CuentasConKeycloakTests(KeycloakDePrueba api) => _api = api;

    [Fact]
    public async Task SinVerificarElCorreoNoSeIniciaSesion_ConElEnlaceLaCuentaQuedaActiva()
    {
        var correo = Correo();
        var creada = await Crear(correo);
        creada.CorreoDeVerificacionEnviado.Should().BeTrue("el realm toma el SMTP de las variables KC_SMTP_*");

        var (estado, cuerpo) = await _api.IniciarSesion(correo, Contrasena);
        estado.Should().Be(HttpStatusCode.BadRequest, cuerpo.ToString());
        cuerpo.GetProperty("error_description").GetString().Should().Be("Account is not fully set up");

        var enlace = await _api.EnlaceDelUltimoCorreo(correo);
        var accion = KeycloakDePrueba.CargaDelJwt(Uri.UnescapeDataString(enlace.Split("key=")[1].Split('&')[0]));
        (accion.GetProperty("exp").GetInt64() - accion.GetProperty("iat").GetInt64()).Should().Be(86400, "el enlace vence a las 24 horas");
        await KeycloakDePrueba.CompletarAccion(enlace);

        (estado, cuerpo) = await _api.IniciarSesion(correo, Contrasena);
        estado.Should().Be(HttpStatusCode.OK);
        KeycloakDePrueba.RolesDelToken(cuerpo).Should().Contain("Postulante").And.NotContain("Becario");

        await Traducir();
        (await Cuenta(creada.Id)).Estado.Should().Be(EstadoDeCuenta.Activa);
        (await Bitacora(nameof(CorreoVerificado), creada.Id)).Should().Be(1);
    }

    [Fact]
    public async Task CincoIntentosFallidosBloqueanLaCuenta15Minutos_YSePuedeRecuperarLaContrasena()
    {
        var correo = Correo();
        var creada = await Crear(correo);
        await KeycloakDePrueba.CompletarAccion(await _api.EnlaceDelUltimoCorreo(correo));

        for (var intento = 0; intento < 5; intento++)
        {
            (await _api.IniciarSesion(correo, "incorrecta123")).Estado.Should().Be(HttpStatusCode.Unauthorized);
            await Task.Delay(TimeSpan.FromSeconds(1.5)); // más de 1 s entre intentos: si no, Keycloak aplica el bloqueo rápido de un minuto
        }
        (await _api.IniciarSesion(correo, Contrasena)).Estado.Should().NotBe(HttpStatusCode.OK, "la cuenta quedó bloqueada");

        await Traducir();
        (await Cuenta(creada.Id)).BloqueadaHasta.Should().BeCloseTo(DateTimeOffset.UtcNow.AddMinutes(15), TimeSpan.FromMinutes(1));
        (await Bitacora(nameof(CuentaBloqueada), creada.Id)).Should().Be(1);

        var recuperacion = await _api.CreateClient().PostAsJsonAsync($"{Ruta}/recuperacion", new { correo });
        recuperacion.StatusCode.Should().Be(HttpStatusCode.Accepted);
        const string nueva = "otraClave6789";
        await KeycloakDePrueba.CompletarAccion(await _api.EnlaceDelUltimoCorreo(correo, correosEsperados: 2), nueva);

        await Traducir();
        (await Bitacora(nameof(ContrasenaRestablecida), creada.Id)).Should().Be(1, "UPDATE_CREDENTIAL no se cuenta dos veces");
        (await _api.IniciarSesion(correo, nueva)).Estado.Should().Be(HttpStatusCode.Unauthorized, "el bloqueo sigue hasta que vence");
        (await Cuenta(creada.Id)).BloqueadaHasta.Should().NotBeNull();
    }

    [Fact]
    public async Task HU_73_FA_3_ElEnlaceVencidoSeRechaza_YElReenvioPermiteVerificarLaCuenta()
    {
        const int vigenciaNormal = 86400;
        var original = await _api.ActionTokenGeneratedByAdminLifespanAsync();
        original.Should().Be(vigenciaNormal);
        var correo = Correo();
        CuentaCreadaDto? creada = null;
        try
        {
            await _api.EstablecerActionTokenGeneratedByAdminLifespanAsync(1);
            creada = await Crear(correo);
            var enlaceVencido = await _api.EnlaceDelUltimoCorreo(correo);
            var accion = KeycloakDePrueba.CargaDelJwt(Uri.UnescapeDataString(enlaceVencido.Split("key=")[1].Split('&')[0]));
            (accion.GetProperty("exp").GetInt64() - accion.GetProperty("iat").GetInt64()).Should().BeLessThanOrEqualTo(1,
                "el realm emite el enlace con la vigencia administrativa configurada (1 s)");
            await Task.Delay(TimeSpan.FromSeconds(2.5));

            var navegador = new KeycloakDePrueba.Navegador();
            var (estado, html, _) = await navegador.AbrirConEstado(HttpMethod.Get, enlaceVencido);
            var rechazado = estado != HttpStatusCode.OK || html.Contains("expir", StringComparison.OrdinalIgnoreCase);
            rechazado.Should().BeTrue($"Keycloak debe rechazar el enlace vencido: {(int)estado} {html}");
            html.Should().NotContain("password-new").And.NotContain("totpSecret");

            var (sesion, cuerpo) = await _api.IniciarSesion(correo, Contrasena);
            sesion.Should().Be(HttpStatusCode.BadRequest, cuerpo.ToString());
            cuerpo.GetProperty("error_description").GetString().Should().Be("Account is not fully set up");
        }
        finally
        {
            await _api.EstablecerActionTokenGeneratedByAdminLifespanAsync(vigenciaNormal);
        }

        var reenvio = await _api.CreateClient().PostAsJsonAsync($"{Ruta}/verificacion/reenvio", new { correo });
        reenvio.StatusCode.Should().Be(HttpStatusCode.Accepted);
        var enlaceNuevo = await _api.EnlaceDelUltimoCorreo(correo, correosEsperados: 2);
        await KeycloakDePrueba.CompletarAccion(enlaceNuevo);

        var (estadoFinal, _) = await _api.IniciarSesion(correo, Contrasena);
        estadoFinal.Should().Be(HttpStatusCode.OK);
        await Traducir();
        (await Cuenta(creada!.Id)).Estado.Should().Be(EstadoDeCuenta.Activa);
        (await Bitacora(nameof(CorreoVerificado), creada.Id)).Should().Be(1);
    }

    [Fact]
    public async Task BecarioHabilitado_ElTokenDeLaMismaCuentaTraeElRolBecario()
    {
        var correo = Correo();
        var creada = await Crear(correo);
        await KeycloakDePrueba.CompletarAccion(await _api.EnlaceDelUltimoCorreo(correo));

        var becarioId = Guid.NewGuid();
        var sobre = new
        {
            eventoId = Guid.NewGuid(), tipo = "BecarioHabilitado", origen = "Ascenso.Programas", ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "prueba-hu73", contenido = new { becarioId, usuarioId = creada.Id }
        };
        (await (await _api.ClienteDeServicio()).PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

        var (estado, cuerpo) = await _api.IniciarSesion(correo, Contrasena);
        estado.Should().Be(HttpStatusCode.OK);
        KeycloakDePrueba.RolesDelToken(cuerpo).Should().Contain(new[] { "Postulante", "Becario" });
        KeycloakDePrueba.CargaDelJwt(cuerpo.GetProperty("access_token").GetString()!)
            .GetProperty("becarioId").GetString().Should().Be(becarioId.ToString());

        // Reintento idempotente cuando el usuario ya tiene atributos previos en Keycloak.
        var reintento = new
        {
            eventoId = Guid.NewGuid(), tipo = "BecarioHabilitado", origen = "Ascenso.Programas", ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "prueba-hu73-reintento", contenido = new { becarioId, usuarioId = creada.Id }
        };
        (await (await _api.ClienteDeServicio()).PostAsJsonAsync("internos/eventos", reintento)).StatusCode.Should().Be(HttpStatusCode.OK);
        await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

        var (estado2, cuerpo2) = await _api.IniciarSesion(correo, Contrasena);
        estado2.Should().Be(HttpStatusCode.OK);
        KeycloakDePrueba.CargaDelJwt(cuerpo2.GetProperty("access_token").GetString()!)
            .GetProperty("becarioId").GetString().Should().Be(becarioId.ToString());
    }

    private static string Correo() => $"postulante-{Guid.NewGuid():N}@prueba.test";

    private async Task<CuentaCreadaDto> Crear(string correo)
    {
        var respuesta = await _api.CreateClient().PostAsJsonAsync(Ruta,
            new { nombre = "Ana Pérez", correo, contrasena = Contrasena, aceptaTratamientoDeDatos = true });
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<CuentaCreadaDto>(ApiJson.Opciones))!;
    }

    private Task<int> Traducir() => _api.Services.GetRequiredService<TrabajoTraducirEventosDeIdentidad>().Ejecutar();

    private async Task<Cuenta> Cuenta(Guid id)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Cuentas.AsNoTracking()
            .SingleAsync(c => c.Id == new Domain.Comun.UsuarioId(id));
    }

    private async Task<int> Bitacora(string evento, Guid id)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return (await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Bitacora.AsNoTracking()
            .Where(b => b.Evento == evento).ToListAsync()).Count(b => b.Datos.Contains(id.ToString()));
    }
}

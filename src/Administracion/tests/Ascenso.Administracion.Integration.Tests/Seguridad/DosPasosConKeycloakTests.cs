using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Infrastructure.Cuentas;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Seguridad;

/// <summary>
/// HU-74 contra Keycloak 26 con el realm del repositorio: código obligatorio para el personal (CA-74.2), postulante sin
/// código (CA-74.5), código vencido, primer ingreso (FA-1), restablecimiento (FA-4) y bloqueo por 5 códigos (CA-74.3).
/// </summary>
[Collection(ColeccionKeycloak.Nombre)]
public sealed class DosPasosConKeycloakTests
{
    private const string Contrasena = "clave12345a";
    private readonly KeycloakDePrueba _api;

    public DosPasosConKeycloakTests(KeycloakDePrueba api) => _api = api;

    [Fact]
    public async Task CA_74_2_ElComiteExternoNecesitaElCodigo_ElVencidoSeRechaza_YLaSesionQuedaEnLaBitacora()
    {
        var (correo, id, secreto) = await Personal(TipoDeUsuario.MiembroDelComite, conAplicacion: true);

        (await _api.IniciarSesion(correo, Contrasena)).Estado.Should().Be(HttpStatusCode.Unauthorized, "falta el código");
        await Task.Delay(1100); // más de 1 s entre intentos fallidos (bloqueo rápido de Keycloak)
        (await _api.IniciarSesion(correo, Contrasena, KeycloakDePrueba.CodigoTotp(secreto, DateTimeOffset.UtcNow.AddMinutes(-3))))
            .Estado.Should().Be(HttpStatusCode.Unauthorized, "el código vencido se rechaza");

        var (estado, cuerpo) = await _api.IniciarSesion(correo, Contrasena, KeycloakDePrueba.CodigoTotp(secreto, DateTimeOffset.UtcNow));
        estado.Should().Be(HttpStatusCode.OK);
        Amr(cuerpo).Should().Contain("otp");

        await Traducir();
        (await Bitacora(nameof(SesionIniciadaConDosPasos), id)).Should().Be(1);
    }

    [Fact]
    public async Task CA_74_5_ElPostulanteEntraSinCodigo()
    {
        var correo = $"postulante-{Guid.NewGuid():N}@prueba.test";
        (await _api.CreateClient().PostAsJsonAsync("api/identidad/cuentas",
            new { nombre = "Ana", correo, contrasena = Contrasena, aceptaTratamientoDeDatos = true })).StatusCode.Should().Be(HttpStatusCode.Created);
        await KeycloakDePrueba.CompletarAccion(await _api.EnlaceDelUltimoCorreo(correo));

        var (estado, cuerpo) = await _api.IniciarSesion(correo, Contrasena);
        estado.Should().Be(HttpStatusCode.OK);
        Amr(cuerpo).Should().NotContain("otp");
    }

    [Fact]
    public async Task FA_1_PrimerIngresoVinculaLaAplicacion_YFA_4_TrasRestablecerSeVuelveAPedir()
    {
        var (correo, id, _) = await Personal(TipoDeUsuario.Coordinador, conAplicacion: false);

        await VincularAplicacionAlIniciarSesion(correo);
        await Traducir();
        (await Bitacora(nameof(SegundoFactorConfigurado), id)).Should().Be(1);
        (await Bitacora(nameof(SesionIniciadaConDosPasos), id)).Should().Be(1);

        // FA-4: la Dirección, con su propia sesión de dos pasos, restablece el segundo factor.
        var (correoDireccion, _, secretoDireccion) = await Personal(TipoDeUsuario.Direccion, conAplicacion: true);
        var (estado, cuerpo) = await _api.IniciarSesion(correoDireccion, Contrasena, KeycloakDePrueba.CodigoTotp(secretoDireccion, DateTimeOffset.UtcNow));
        estado.Should().Be(HttpStatusCode.OK);
        var direccion = _api.CreateClient();
        direccion.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", cuerpo.GetProperty("access_token").GetString());
        var restablecido = await direccion.PostAsync($"api/identidad/usuarios/{id}/restablecer-segundo-factor", null);
        restablecido.StatusCode.Should().Be(HttpStatusCode.NoContent, restablecido.Headers.WwwAuthenticate + await restablecido.Content.ReadAsStringAsync());

        await VincularAplicacionAlIniciarSesion(correo);
        await Traducir();
        (await Bitacora(nameof(SegundoFactorConfigurado), id)).Should().Be(2);
    }

    [Fact]
    public async Task CA_74_3_CincoCodigosIncorrectosBloquean_YSoloEsoCuentaComoVerificacionFallida()
    {
        var (correo, id, _) = await Personal(TipoDeUsuario.Direccion, conAplicacion: true);
        var (otroCorreo, otroId, _) = await Personal(TipoDeUsuario.AdministradorFinanciero, conAplicacion: true);

        var navegador = new KeycloakDePrueba.Navegador();
        var pagina = await IngresarContrasena(navegador, correo, Contrasena);
        pagina.Should().Contain("name=\"otp\"", "después de la contraseña se pide el código");
        for (var intento = 0; intento < 5; intento++)
        {
            await Task.Delay(1500);
            pagina = await KeycloakDePrueba.EnviarFormulario(navegador, pagina, new Dictionary<string, string> { ["otp"] = "000000" });
        }

        // Cinco contraseñas incorrectas de otra persona del personal: bloquean, pero no son fallos del segundo factor.
        for (var intento = 0; intento < 5; intento++)
        {
            await Task.Delay(1500);
            await IngresarContrasena(new KeycloakDePrueba.Navegador(), otroCorreo, "incorrecta123");
        }

        await Traducir();
        (await Bitacora(nameof(VerificacionEnDosPasosFallida), id)).Should().Be(1);
        (await Bitacora(nameof(VerificacionEnDosPasosFallida), otroId)).Should().Be(0);
        await using var alcance = _api.Services.CreateAsyncScope();
        (await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Outbox.AsNoTracking()
                .Where(o => o.Tipo == nameof(VerificacionEnDosPasosFallida)).ToListAsync())
            .Should().Contain(o => o.Contenido.Contains(id.ToString()) && o.Contenido.Contains("bloqueadaHasta"), "Comunicaciones avisa al usuario");
    }

    /// <summary>Personal dado de alta en Keycloak y en Administración (HU-75), con o sin la aplicación vinculada.</summary>
    private async Task<(string Correo, Guid Id, string Secreto)> Personal(string tipo, bool conAplicacion)
    {
        var correo = $"{tipo.ToLowerInvariant()}-{Guid.NewGuid():N}@prueba.test";
        var secreto = $"secreto-{Guid.NewGuid():N}";
        var id = await _api.CrearPersonalEnKeycloak(correo, Contrasena, tipo, conAplicacion ? secreto : null);

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        db.Usuarios.Add(Usuario.CrearInterno(new UsuarioId(id), Correo.Crear(correo).Valor, "Personal",
            TipoDeUsuario.Base.Single(t => t.Codigo == tipo), Alcance.Todos, DateTimeOffset.UtcNow).Valor);
        await db.SaveChangesAsync();
        return (correo, id, secreto);
    }

    private async Task<string> IngresarContrasena(KeycloakDePrueba.Navegador navegador, string correo, string contrasena)
    {
        var inicio = await _api.AbrirInicioDeSesion(navegador);
        return await KeycloakDePrueba.EnviarFormulario(navegador, inicio,
            new Dictionary<string, string> { ["username"] = correo, ["password"] = contrasena, ["credentialId"] = "" });
    }

    /// <summary>FA-1: tras la contraseña Keycloak muestra el secreto para vincular la aplicación y pide confirmar un código.</summary>
    private async Task VincularAplicacionAlIniciarSesion(string correo)
    {
        var navegador = new KeycloakDePrueba.Navegador();
        var pagina = await IngresarContrasena(navegador, correo, Contrasena);
        var secreto = KeycloakDePrueba.CampoOculto(pagina, "totpSecret");
        secreto.Should().NotBeNullOrEmpty("el personal sin aplicación vinculada debe configurarla antes de entrar");

        var fin = await KeycloakDePrueba.EnviarFormulario(navegador, pagina, new Dictionary<string, string>
        {
            ["totp"] = KeycloakDePrueba.CodigoTotp(secreto!, DateTimeOffset.UtcNow), ["totpSecret"] = secreto!, ["userLabel"] = "pruebas"
        });
        fin.Should().BeEmpty("al confirmar el código la sesión se abre y Keycloak vuelve al portal");
    }

    private static IReadOnlyList<string> Amr(JsonElement cuerpo) =>
        KeycloakDePrueba.CargaDelJwt(cuerpo.GetProperty("access_token").GetString()!).TryGetProperty("amr", out var amr)
            ? amr.EnumerateArray().Select(m => m.GetString()!).ToList()
            : Array.Empty<string>();

    private Task<int> Traducir() => _api.Services.GetRequiredService<TrabajoTraducirEventosDeIdentidad>().Ejecutar();

    private async Task<int> Bitacora(string evento, Guid id)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return (await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Bitacora.AsNoTracking()
            .Where(b => b.Evento == evento).ToListAsync()).Count(b => b.Datos.Contains(id.ToString()));
    }
}

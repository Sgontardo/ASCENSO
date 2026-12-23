using System.Net;
using System.Net.Http.Json;
using Ascenso.Administracion.Application.Cuentas;
using Ascenso.Administracion.Domain.Cuentas;
using Ascenso.Administracion.Infrastructure.Cuentas;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Infrastructure.Usuarios;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Cuentas;

/// <summary>
/// HU-73 con el proveedor de identidad simulado: reglas del formulario, correo duplicado sin revelar datos, enlaces que
/// no revelan si el correo tiene cuenta, traducción de los eventos de Keycloak y rol Becario por eventos de Programas.
/// Lo que hace Keycloak de verdad (verificación, bloqueo, recuperación) se prueba en <see cref="CuentasConKeycloakTests"/>.
/// </summary>
public sealed class CuentasApiTests : IClassFixture<ApiDePrueba>
{
    private const string Ruta = "api/identidad/cuentas";
    private readonly ApiDePrueba _api;

    public CuentasApiTests(ApiDePrueba api) => _api = api;

    private ProveedorDeIdentidadSimulado Proveedor => _api.Services.GetRequiredService<ProveedorDeIdentidadSimulado>();
    private FuenteDeEventosSimulada Eventos => _api.Services.GetRequiredService<FuenteDeEventosSimulada>();

    [Fact]
    public async Task CrearCuenta_QuedaPendienteConRolPostulante_SeEnviaLaVerificacionYSeRegistraCuentaCreada()
    {
        var correo = Correo();
        var respuesta = await _api.CreateClient().PostAsJsonAsync(Ruta, Solicitud(correo));
        respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
        var creada = (await respuesta.Content.ReadFromJsonAsync<CuentaCreadaDto>(ApiJson.Opciones))!;
        creada.Estado.Should().Be("PendienteDeVerificacion");
        creada.Roles.Should().Equal("Postulante");
        creada.CorreoDeVerificacionEnviado.Should().BeTrue();

        var enKeycloak = Proveedor.Cuenta(new(creada.Id))!;
        enKeycloak.Roles.Should().Contain("Postulante");
        enKeycloak.Verificaciones.Should().Be(1);
        (await Bitacora(nameof(CuentaCreada))).Should().Contain(b => b.Datos.Contains(creada.Id.ToString()));
    }

    [Fact]
    public async Task CorreoYaRegistrado_SeRechazaSinRevelarLaCuentaYOfreceRecuperar()
    {
        var cliente = _api.CreateClient();
        foreach (var correo in new[] { ApiDePrueba.CorreoDeBecario, Correo() })
        {
            if (correo != ApiDePrueba.CorreoDeBecario) await cliente.PostAsJsonAsync(Ruta, Solicitud(correo));
            var respuesta = await cliente.PostAsJsonAsync(Ruta, Solicitud(correo.ToUpperInvariant()));
            respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
            var problema = await respuesta.Content.ReadAsStringAsync();
            problema.Should().Contain("Cuentas.CorreoNoDisponible").And.Contain("recuperarContrasena").And.NotContain("Becario");
        }
    }

    [Theory]
    [InlineData("corta1", true, "Validacion.ContrasenaDebil")]
    [InlineData("clave12345a", false, "Validacion.TratamientoDeDatosNoAceptado")]
    public async Task ContrasenaDebilOSinAceptarDatos_NoCreaLaCuenta(string contrasena, bool acepta, string codigo)
    {
        var correo = Correo();
        var respuesta = await _api.CreateClient().PostAsJsonAsync(Ruta, new { nombre = "Ana", correo, contrasena, aceptaTratamientoDeDatos = acepta });
        respuesta.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Be(codigo);
        (await Proveedor.BuscarPorCorreoAsync(Domain.Usuarios.Correo.Crear(correo).Valor)).Valor.Should().BeNull();
    }

    [Fact]
    public async Task SinCorreoDeVerificacion_LaCuentaSeCreaYSeOfreceReenviar()
    {
        Proveedor.FallarCorreos = true;
        try
        {
            var respuesta = await _api.CreateClient().PostAsJsonAsync(Ruta, Solicitud(Correo()));
            respuesta.StatusCode.Should().Be(HttpStatusCode.Created);
            (await respuesta.Content.ReadFromJsonAsync<CuentaCreadaDto>(ApiJson.Opciones))!.CorreoDeVerificacionEnviado.Should().BeFalse();
        }
        finally
        {
            Proveedor.FallarCorreos = false;
        }
    }

    [Fact]
    public async Task ReenviarYRecuperar_RespondenIgualExistaONoLaCuenta()
    {
        var cliente = _api.CreateClient();
        var correo = Correo();
        var creada = (await (await cliente.PostAsJsonAsync(Ruta, Solicitud(correo))).Content.ReadFromJsonAsync<CuentaCreadaDto>(ApiJson.Opciones))!;

        foreach (var destino in new[] { correo, Correo() })
        {
            (await cliente.PostAsJsonAsync($"{Ruta}/verificacion/reenvio", new { correo = destino })).StatusCode.Should().Be(HttpStatusCode.Accepted);
            (await cliente.PostAsJsonAsync($"{Ruta}/recuperacion", new { correo = destino })).StatusCode.Should().Be(HttpStatusCode.Accepted);
        }
        var cuenta = Proveedor.Cuenta(new(creada.Id))!;
        cuenta.Verificaciones.Should().Be(2);
        cuenta.Recuperaciones.Should().Be(1);
    }

    [Fact]
    public async Task EventosDeKeycloak_Repetidos_SeTraducenUnaSolaVezALaBitacora()
    {
        var creada = (await (await _api.CreateClient().PostAsJsonAsync(Ruta, Solicitud(Correo())))
            .Content.ReadFromJsonAsync<CuentaCreadaDto>(ApiJson.Opciones))!;
        var ahora = DateTimeOffset.UtcNow;
        Eventos.Agregar("CUSTOM_REQUIRED_ACTION", creada.Id, ahora,
            detalles: new Dictionary<string, string> { ["custom_required_action"] = "VERIFY_EMAIL" });
        Eventos.Agregar("USER_DISABLED_BY_TEMPORARY_LOCKOUT", creada.Id, ahora.AddSeconds(1),
            detalles: new Dictionary<string, string> { ["num_failures"] = "2", ["not_before"] = ahora.AddMinutes(1).UtcDateTime.ToString("s") });
        Eventos.Agregar("USER_DISABLED_BY_TEMPORARY_LOCKOUT", creada.Id, ahora.AddSeconds(2),
            detalles: new Dictionary<string, string> { ["num_failures"] = "5", ["not_before"] = ahora.AddMinutes(15).UtcDateTime.ToString("s") });
        Eventos.Agregar("UPDATE_CREDENTIAL", creada.Id, ahora.AddSeconds(3),
            detalles: new Dictionary<string, string> { ["credential_type"] = "password" });
        Eventos.Agregar("UPDATE_PASSWORD", creada.Id, ahora.AddSeconds(3));

        var trabajo = _api.Services.GetRequiredService<TrabajoTraducirEventosDeIdentidad>();
        (await trabajo.Ejecutar()).Should().Be(3, "ni el bloqueo rápido de un minuto (2 intentos) ni UPDATE_CREDENTIAL cuentan");
        (await trabajo.Ejecutar()).Should().Be(0);

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var cuenta = await db.Cuentas.AsNoTracking().SingleAsync(c => c.Id == new Domain.Comun.UsuarioId(creada.Id));
        cuenta.Estado.Should().Be(EstadoDeCuenta.Activa);
        cuenta.BloqueadaHasta.Should().NotBeNull("el bloqueo dura hasta que vence, igual que en Keycloak");
        foreach (var evento in new[] { nameof(CorreoVerificado), nameof(CuentaBloqueada), nameof(ContrasenaRestablecida) })
            (await Bitacora(evento)).Count(b => b.Datos.Contains(creada.Id.ToString())).Should().Be(1, evento);
        (await db.Outbox.AsNoTracking().Where(o => o.Tipo == nameof(CuentaBloqueada)).ToListAsync())
            .Should().Contain(o => o.Contenido.Contains(creada.Id.ToString()) && o.Contenido.Contains("bloqueadaHasta"));
    }

    [Fact]
    public async Task BecarioHabilitado_AgregaElRolBecarioALaMismaCuenta()
    {
        var creada = (await (await _api.CreateClient().PostAsJsonAsync(Ruta, Solicitud(Correo())))
            .Content.ReadFromJsonAsync<CuentaCreadaDto>(ApiJson.Opciones))!;
        var becarioId = Guid.NewGuid();
        var sobre = new
        {
            eventoId = Guid.NewGuid(), tipo = "BecarioHabilitado", origen = "Ascenso.Programas", ocurridoEn = DateTimeOffset.UtcNow,
            correlacion = "prueba-hu73", contenido = new { becarioId, usuarioId = creada.Id }
        };
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        await _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

        var enKeycloak = Proveedor.Cuenta(new(creada.Id))!;
        enKeycloak.Roles.Should().BeEquivalentTo(new[] { "Postulante", "Becario" });
        enKeycloak.Atributos.Should().ContainKey("becarioId").WhoseValue.Should().Be(becarioId.ToString());
        await using var alcance = _api.Services.CreateAsyncScope();
        var cuenta = await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Cuentas.AsNoTracking()
            .SingleAsync(c => c.Id == new Domain.Comun.UsuarioId(creada.Id));
        cuenta.Roles.Should().Equal("Postulante", "Becario");
    }

    private static string Correo() => $"postulante-{Guid.NewGuid():N}@prueba.test";

    private static object Solicitud(string correo) =>
        new { nombre = "Ana Pérez", correo, contrasena = "clave12345a", aceptaTratamientoDeDatos = true };

    private async Task<List<RegistroDeBitacora>> Bitacora(string evento)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Bitacora.AsNoTracking()
            .Where(b => b.Evento == evento).ToListAsync();
    }
}

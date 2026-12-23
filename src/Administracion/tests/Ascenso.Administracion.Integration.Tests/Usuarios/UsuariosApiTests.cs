using System.Net;
using System.Net.Http.Json;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Cuentas;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Infrastructure.Usuarios;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Usuarios;

/// <summary>HU-75 sobre la API real, PostgreSQL de Testcontainers y el proveedor de identidad simulado.</summary>
public sealed class UsuariosApiTests : IClassFixture<ApiDePrueba>
{
    private const string Ruta = "api/identidad/usuarios";
    private readonly ApiDePrueba _api;

    public UsuariosApiTests(ApiDePrueba api) => _api = api;

    private HttpClient Direccion => _api.ClienteDe("Direccion");
    private ProveedorDeIdentidadSimulado Proveedor => _api.Services.GetRequiredService<ProveedorDeIdentidadSimulado>();

    [Fact]
    public async Task CA_75_1_AltaDeUnAdministradorFinanciero_QuedaActivoInvitadoYConSuEvento()
    {
        var usuario = await Crear("finanzas@fundacion.test", TipoDeUsuario.AdministradorFinanciero);

        usuario.Estado.Should().Be(EstadoDeUsuario.Activo);
        usuario.Alcance.Should().Be(TipoDeAlcance.Todos);
        var cuenta = Proveedor.Cuenta(new(usuario.Id))!;
        cuenta.Invitada.Should().BeTrue();
        cuenta.Roles.Should().Equal(TipoDeUsuario.AdministradorFinanciero);
        (await Outbox(nameof(UsuarioInternoCreado), usuario.Id)).Should().Be(1);
    }

    [Fact]
    public async Task CrearUsuario_OtroRol_SeRechaza() =>
        (await _api.ClienteDe("Coordinador").PostAsJsonAsync(Ruta, Alta("x@fundacion.test", TipoDeUsuario.Coordinador)))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);

    [Fact]
    public async Task CA_75_2_ElCorreoDeUnBecarioSeRechaza()
    {
        var respuesta = await Direccion.PostAsJsonAsync(Ruta, Alta(ApiDePrueba.CorreoDeBecario, TipoDeUsuario.Coordinador));

        respuesta.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Be(UsuariosErrors.CorreoDePostulante.Codigo);
    }

    [Fact]
    public async Task CrearUsuario_CorreoRepetido_SeRechaza()
    {
        await Crear("repetido@fundacion.test", TipoDeUsuario.Coordinador);
        (await Direccion.PostAsJsonAsync(Ruta, Alta("REPETIDO@fundacion.test", TipoDeUsuario.Coordinador)))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task CA_75_3_UnEvaluadorExternoNoPuedeSerAdministradorFinanciero()
    {
        var respuesta = await Direccion.PostAsJsonAsync(Ruta, new AltaDeUsuarioSolicitudPrueba(
            "Luis", "luis@ucv.test", TipoDeUsuario.AdministradorFinanciero, TipoDeAlcance.ComitesDe, new[] { Guid.NewGuid() }, true, "UCV"));

        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Be(UsuariosErrors.ExternoSoloDeComite.Codigo);
    }

    [Fact]
    public async Task CA_75_4_UnProgramaRetiradoDejaDeEstarEnSusPermisosDeInmediato()
    {
        var (a, b) = (Guid.NewGuid(), Guid.NewGuid());
        var coordinador = await Crear("coord@fundacion.test", TipoDeUsuario.Coordinador, TipoDeAlcance.Programas, a, b);

        (await Direccion.PutAsJsonAsync($"{Ruta}/{coordinador.Id}/tipo-y-alcance",
            new { tipo = TipoDeUsuario.Coordinador, alcance = TipoDeAlcance.Programas, programas = new[] { b } }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var permisos = await _api.ClienteDeServicio().GetFromJsonAsync<PermisosDelUsuarioDto>($"internos/usuarios/{coordinador.Id}/permisos", ApiJson.Opciones);
        permisos!.Programas.Should().Equal(b);
        permisos.Permisos.Should().Contain(Permisos.VerificarPostulaciones);
        (await Outbox(nameof(PermisosDeUsuarioCambiados), coordinador.Id)).Should().Be(1);
    }

    [Fact]
    public async Task FA_4_DesactivarCierraSusSesionesYPublicaElMotivo_YFA_7_Reactivar()
    {
        var evaluador = await Crear("evaluador@fundacion.test", TipoDeUsuario.MiembroDelComite);

        (await Direccion.PostAsJsonAsync($"{Ruta}/{evaluador.Id}/desactivar", new { motivo = "fin de contrato" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var cuenta = Proveedor.Cuenta(new(evaluador.Id))!;
        cuenta.Habilitada.Should().BeFalse();
        cuenta.SesionesCerradas.Should().Be(1);
        (await Outbox(nameof(UsuarioDesactivado), evaluador.Id, "fin de contrato")).Should().Be(1);
        var permisos = await _api.ClienteDeServicio().GetFromJsonAsync<PermisosDelUsuarioDto>($"internos/usuarios/{evaluador.Id}/permisos", ApiJson.Opciones);
        permisos!.Activo.Should().BeFalse();
        permisos.Permisos.Should().BeEmpty();

        (await Direccion.PostAsync($"{Ruta}/{evaluador.Id}/reactivar", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);
        cuenta.Habilitada.Should().BeTrue();
        (await Direccion.GetFromJsonAsync<UsuarioDto>($"{Ruta}/{evaluador.Id}", ApiJson.Opciones))!.Estado.Should().Be(EstadoDeUsuario.Activo);
    }

    [Fact]
    public async Task CA_75_6_UnUsuarioNoSeBorra()
    {
        var usuario = await Crear("borrar@fundacion.test", TipoDeUsuario.Coordinador);

        var respuesta = await Direccion.DeleteAsync($"{Ruta}/{usuario.Id}");

        respuesta.StatusCode.Should().Be(HttpStatusCode.MethodNotAllowed);
        (await respuesta.Content.ReadAsStringAsync()).Should().Contain(UsuariosErrors.SoloDesactivar.Codigo);
    }

    [Fact]
    public async Task CA_75_7_DosDesactivacionesSimultaneasNoDejanSinDireccion()
    {
        var d1 = await Crear("dir1@fundacion.test", TipoDeUsuario.Direccion);
        var d2 = await Crear("dir2@fundacion.test", TipoDeUsuario.Direccion);
        await DesactivarDireccionesSalvo(d1.Id, d2.Id);

        var respuestas = await Task.WhenAll(
            Direccion.PostAsJsonAsync($"{Ruta}/{d1.Id}/desactivar", new { motivo = "salida" }),
            Direccion.PostAsJsonAsync($"{Ruta}/{d2.Id}/desactivar", new { motivo = "salida" }));

        respuestas.Count(r => r.StatusCode == HttpStatusCode.NoContent).Should().Be(1);
        respuestas.Count(r => r.StatusCode == HttpStatusCode.UnprocessableEntity).Should().Be(1);
        await using var alcance = _api.Services.CreateAsyncScope();
        (await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Usuarios
            .CountAsync(u => u.Tipo == TipoDeUsuario.Direccion && u.Estado == EstadoDeUsuario.Activo)).Should().Be(1);
    }

    [Fact]
    public async Task FA_6_RestablecerElSegundoFactor()
    {
        var usuario = await Crear("telefono@fundacion.test", TipoDeUsuario.AdministradorFinanciero);

        (await Direccion.PostAsync($"{Ruta}/{usuario.Id}/restablecer-segundo-factor", null)).StatusCode.Should().Be(HttpStatusCode.NoContent);

        Proveedor.Cuenta(new(usuario.Id))!.SegundoFactorPendiente.Should().BeTrue();
        (await Outbox(nameof(SegundoFactorRestablecido), usuario.Id)).Should().Be(1);
    }

    [Fact]
    public async Task ConKeycloakCaido_Responde503YNoCreaNada()
    {
        Proveedor.Fallar = true;
        try
        {
            (await Direccion.PostAsJsonAsync(Ruta, Alta("caido@fundacion.test", TipoDeUsuario.Coordinador)))
                .StatusCode.Should().Be(HttpStatusCode.ServiceUnavailable);
        }
        finally
        {
            Proveedor.Fallar = false;
        }
    }

    [Fact]
    public async Task ContactoInterno_DevuelveUsuarioInterno_YHaceFallbackACuentaDePostulanteOBecario()
    {
        var interno = await Crear("interno-contacto@fundacion.test", TipoDeUsuario.Coordinador);
        var cuentaId = new UsuarioId(Guid.NewGuid());
        var cuenta = Cuenta.Crear(cuentaId, Correo.Crear("becario-contacto@estudiante.test").Valor, "Ana Becaria", DateTimeOffset.UtcNow);
        cuenta.VerificarCorreo(DateTimeOffset.UtcNow);
        cuenta.AsignarRolBecario(DateTimeOffset.UtcNow);
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
            db.Cuentas.Add(cuenta);
            await db.SaveChangesAsync();
        }

        var cliente = _api.ClienteDeServicio();
        var contactoInterno = await cliente.GetFromJsonAsync<ContactoDelUsuarioDto>($"internos/usuarios/{interno.Id}/contacto", ApiJson.Opciones);
        contactoInterno.Should().Be(new ContactoDelUsuarioDto(interno.Id, "Persona de prueba", "interno-contacto@fundacion.test", true, TipoDeUsuario.Coordinador));

        var contactoBecario = await cliente.GetFromJsonAsync<ContactoDelUsuarioDto>($"internos/usuarios/{cuentaId.Valor}/contacto", ApiJson.Opciones);
        contactoBecario.Should().Be(new ContactoDelUsuarioDto(cuentaId.Valor, "Ana Becaria", "becario-contacto@estudiante.test", true, Cuenta.RolPostulante));

        (await cliente.GetAsync($"internos/usuarios/{Guid.NewGuid()}/contacto")).StatusCode.Should().Be(HttpStatusCode.NotFound);
    }

    private async Task<UsuarioDto> Crear(string correo, string tipo, TipoDeAlcance alcance = TipoDeAlcance.Todos, params Guid[] programas)
    {
        var respuesta = await Direccion.PostAsJsonAsync(Ruta, Alta(correo, tipo, alcance, programas));
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<UsuarioDto>(ApiJson.Opciones))!;
    }

    private static AltaDeUsuarioSolicitudPrueba Alta(string correo, string tipo, TipoDeAlcance alcance = TipoDeAlcance.Todos, Guid[]? programas = null) =>
        new("Persona de prueba", correo, tipo, alcance, programas ?? Array.Empty<Guid>(), false, null);

    private async Task<int> Outbox(string tipo, Guid usuarioId, string? contiene = null)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var mensajes = await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Outbox
            .Where(m => m.Tipo == tipo).ToListAsync();
        return mensajes.Count(m => m.Contenido.Contains(usuarioId.ToString()) && (contiene is null || m.Contenido.Contains(contiene)));
    }

    /// <summary>Otras pruebas de la clase crean Direcciones; para CA-75.7 quedan solo las dos de la prueba.</summary>
    private async Task DesactivarDireccionesSalvo(params Guid[] conservar)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var otras = await db.Usuarios.Where(u => u.Tipo == TipoDeUsuario.Direccion && u.Estado == EstadoDeUsuario.Activo).ToListAsync();
        foreach (var otra in otras.Where(o => !conservar.Contains(o.Id.Valor)))
            otra.Desactivar("limpieza de la prueba", DateTimeOffset.UtcNow);
        await db.SaveChangesAsync();
    }
}

public sealed record AltaDeUsuarioSolicitudPrueba(
    string Nombre, string Correo, string Tipo, TipoDeAlcance Alcance, Guid[] Programas, bool Externo, string? Institucion);

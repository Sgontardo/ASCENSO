using System.Net;
using System.Net.Http.Json;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Infrastructure.Usuarios;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Usuarios;

/// <summary>HU-76 sobre la API real, PostgreSQL de Testcontainers y el proveedor de identidad simulado.</summary>
public sealed class TiposDeUsuarioApiTests : IClassFixture<ApiDePrueba>
{
    private const string Ruta = "api/identidad/tipos-de-usuario";
    private readonly ApiDePrueba _api;

    public TiposDeUsuarioApiTests(ApiDePrueba api) => _api = api;

    private HttpClient Direccion => _api.ClienteDe("Direccion");
    private ProveedorDeIdentidadSimulado Proveedor => _api.Services.GetRequiredService<ProveedorDeIdentidadSimulado>();

    [Fact]
    public async Task ListarTipos_Direccion_VeLosTiposBaseConSusPermisos()
    {
        var tipos = await Direccion.GetFromJsonAsync<List<TipoDeUsuarioDto>>(Ruta, ApiJson.Opciones);

        tipos!.Where(t => t.EsBase).Select(t => t.Codigo).Should().BeEquivalentTo(
            TipoDeUsuario.Coordinador, TipoDeUsuario.MiembroDelComite, TipoDeUsuario.AdministradorFinanciero, TipoDeUsuario.Direccion);
        tipos.Should().OnlyContain(t => t.RequiereSegundoFactor);
        tipos.Single(t => t.Codigo == TipoDeUsuario.MiembroDelComite).Permisos
            .Should().Equal(Permisos.EvaluarPostulaciones, Permisos.VerDatosSocioeconomicos);

        var catalogo = await Direccion.GetFromJsonAsync<CatalogoDePermisosDto>("api/identidad/permisos", ApiJson.Opciones);
        catalogo!.Permisos.Should().Contain(Permisos.GestionarTiposDeUsuario);
        catalogo.Incompatibles.Should().Contain(new ParIncompatibleDto(Permisos.EvaluarPostulaciones, Permisos.EmitirRanking));
    }

    [Fact]
    public async Task GestionarTipos_OtroRol_SeRechaza()
    {
        (await _api.ClienteDe("Coordinador").GetAsync(Ruta)).StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.ClienteDe("Coordinador").PostAsJsonAsync(Ruta, new { nombre = "Intruso", permisos = new[] { Permisos.ExportarReportes } }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task FA_2_NuevoTipoDisponibleParaAsignarYNombreRepetidoRechazado()
    {
        var tipo = await CrearTipo("Asistente de programa", Permisos.VerificarPostulaciones);

        tipo.Codigo.Should().Be("AsistenteDePrograma");
        (await Outbox(nameof(TipoDeUsuarioCreado), tipo.Codigo)).Should().Be(1);
        var usuario = await CrearUsuario("asistente@fundacion.test", tipo.Codigo);
        Proveedor.Cuenta(new(usuario.Id))!.Roles.Should().Equal(TipoDeUsuario.RolPersonalInterno);

        var repetido = await Direccion.PostAsJsonAsync(Ruta, new { nombre = "asistente de PROGRAMA", permisos = new[] { Permisos.EvaluarPausas } });
        await DebeSer(repetido, HttpStatusCode.UnprocessableEntity, TiposDeUsuarioErrors.NombreEnUso.Codigo);
    }

    [Fact]
    public async Task CA_76_2_PermisosIncompatiblesNoSeGuardan()
    {
        var respuesta = await Direccion.PutAsJsonAsync($"{Ruta}/{TipoDeUsuario.MiembroDelComite}/permisos",
            new { permisos = new[] { Permisos.EvaluarPostulaciones, Permisos.EmitirRanking } });

        await DebeSer(respuesta, HttpStatusCode.UnprocessableEntity, "TiposDeUsuario.PermisosIncompatibles");
        (await Tipo(TipoDeUsuario.MiembroDelComite)).Permisos.Should().NotContain(Permisos.EmitirRanking);
    }

    [Fact]
    public async Task CA_76_5_VistaPreviaConLosAfectadosYCambioConLaListaAnteriorYLaNueva()
    {
        var tipo = await CrearTipo("Revisor regional", Permisos.VerificarPostulaciones);
        await CrearUsuario("revisor1@fundacion.test", tipo.Codigo);
        await CrearUsuario("revisor2@fundacion.test", tipo.Codigo);
        var nuevos = new[] { Permisos.VerificarPostulaciones, Permisos.ExportarReportes };

        var vista = await (await Direccion.PostAsJsonAsync($"{Ruta}/{tipo.Codigo}/permisos/vista-previa", new { permisos = nuevos }))
            .Content.ReadFromJsonAsync<VistaPreviaDePermisosDto>(ApiJson.Opciones);
        vista!.UsuariosAfectados.Should().Be(2);
        vista.Agregados.Should().Equal(Permisos.ExportarReportes);
        vista.Quitados.Should().BeEmpty();
        (await Tipo(tipo.Codigo)).Permisos.Should().NotContain(Permisos.ExportarReportes, "la vista previa no guarda");

        (await Direccion.PutAsJsonAsync($"{Ruta}/{tipo.Codigo}/permisos", new { permisos = nuevos }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var registro = (await db.Bitacora.Where(b => b.Evento == nameof(PermisosDeTipoCambiados)).ToListAsync())
            .Single(b => b.Datos.Contains(tipo.Codigo));
        registro.ActorRol.Should().Be(TipoDeUsuario.Direccion);
        registro.Datos.Should().Contain("permisosAnteriores").And.Contain("permisosNuevos").And.Contain(Permisos.ExportarReportes);
    }

    [Fact]
    public async Task CA_76_1_ElPermisoAgregadoRigeDesdeLaSiguienteOperacion()
    {
        var tipo = await CrearTipo("Analista de reportes", Permisos.ConsultarBitacora);
        var usuario = await CrearUsuario("analista@fundacion.test", tipo.Codigo);
        (await Permisos_(usuario.Id)).Should().NotContain(Permisos.ExportarReportes);

        await Direccion.PutAsJsonAsync($"{Ruta}/{tipo.Codigo}/permisos",
            new { permisos = new[] { Permisos.ConsultarBitacora, Permisos.ExportarReportes } });

        (await Permisos_(usuario.Id)).Should().Contain(Permisos.ExportarReportes);
    }

    [Fact]
    public async Task CA_76_3_UnTipoEnUsoNoSeEliminaYAlReactivarSePideOtroTipo()
    {
        var tipo = await CrearTipo("Apoyo temporal", Permisos.ResponderConsultas);
        var usuario = await CrearUsuario("temporal@fundacion.test", tipo.Codigo);

        var enUso = await Direccion.DeleteAsync($"{Ruta}/{tipo.Codigo}");
        await DebeSer(enUso, HttpStatusCode.UnprocessableEntity, "TiposDeUsuario.TipoEnUso");

        (await Direccion.PostAsJsonAsync($"api/identidad/usuarios/{usuario.Id}/desactivar", new { motivo = "fin del apoyo" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Direccion.DeleteAsync($"{Ruta}/{tipo.Codigo}")).StatusCode.Should().Be(HttpStatusCode.NoContent);
        (await Direccion.GetAsync($"{Ruta}/{tipo.Codigo}")).StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await Outbox(nameof(TipoDeUsuarioEliminado), tipo.Codigo)).Should().Be(1);

        var sinTipo = await Direccion.PostAsync($"api/identidad/usuarios/{usuario.Id}/reactivar", null);
        await DebeSer(sinTipo, HttpStatusCode.UnprocessableEntity, UsuariosErrors.TipoEliminadoAlReactivar.Codigo);

        (await Direccion.PostAsJsonAsync($"api/identidad/usuarios/{usuario.Id}/reactivar", new { tipo = TipoDeUsuario.Coordinador }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        var cuenta = Proveedor.Cuenta(new(usuario.Id))!;
        cuenta.Roles.Should().Equal(TipoDeUsuario.Coordinador);
        cuenta.Habilitada.Should().BeTrue();
    }

    [Fact]
    public async Task EliminarTipo_TipoBase_SeRechaza() =>
        await DebeSer(await Direccion.DeleteAsync($"{Ruta}/{TipoDeUsuario.AdministradorFinanciero}"),
            HttpStatusCode.UnprocessableEntity, TiposDeUsuarioErrors.TipoBaseNoSeElimina.Codigo);

    [Fact]
    public async Task CA_76_4_ALaDireccionNoSeLeQuitaGestionarUsuarios()
    {
        var direccion = await Tipo(TipoDeUsuario.Direccion);

        var respuesta = await Direccion.PutAsJsonAsync($"{Ruta}/{TipoDeUsuario.Direccion}/permisos",
            new { permisos = direccion.Permisos.Where(p => p != Permisos.GestionarUsuarios).ToArray() });

        await DebeSer(respuesta, HttpStatusCode.UnprocessableEntity, TiposDeUsuarioErrors.PermisosProtegidosDeDireccion.Codigo);
    }

    [Fact]
    public async Task FA_5_ElRolBecarioNoSeEdita() =>
        await DebeSer(await Direccion.PutAsJsonAsync($"{Ruta}/Becario/permisos", new { permisos = new[] { Permisos.ExportarReportes } }),
            HttpStatusCode.UnprocessableEntity, TiposDeUsuarioErrors.RolExternoNoEditable.Codigo);

    private async Task<TipoDeUsuarioDto> CrearTipo(string nombre, params string[] permisos)
    {
        var respuesta = await Direccion.PostAsJsonAsync(Ruta, new { nombre, permisos });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<TipoDeUsuarioDto>(ApiJson.Opciones))!;
    }

    private async Task<TipoDeUsuarioDto> Tipo(string codigo) =>
        (await Direccion.GetFromJsonAsync<TipoDeUsuarioDto>($"{Ruta}/{codigo}", ApiJson.Opciones))!;

    private async Task<UsuarioDto> CrearUsuario(string correo, string tipo)
    {
        var respuesta = await Direccion.PostAsJsonAsync("api/identidad/usuarios",
            new AltaDeUsuarioSolicitudPrueba("Persona de prueba", correo, tipo, TipoDeAlcance.Todos, Array.Empty<Guid>(), false, null));
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<UsuarioDto>(ApiJson.Opciones))!;
    }

    private async Task<IReadOnlyCollection<string>> Permisos_(Guid usuarioId) =>
        (await _api.ClienteDeServicio().GetFromJsonAsync<PermisosDelUsuarioDto>($"internos/usuarios/{usuarioId}/permisos", ApiJson.Opciones))!.Permisos;

    private static async Task DebeSer(HttpResponseMessage respuesta, HttpStatusCode estado, string codigo)
    {
        respuesta.StatusCode.Should().Be(estado, await respuesta.Content.ReadAsStringAsync());
        (await respuesta.Content.ReadFromJsonAsync<ProblemDetails>())!.Title.Should().Be(codigo);
    }

    private async Task<int> Outbox(string tipo, string contiene)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return (await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().Outbox
            .Where(m => m.Tipo == tipo).ToListAsync()).Count(m => m.Contenido.Contains(contiene));
    }
}

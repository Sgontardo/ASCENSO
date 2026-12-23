using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Ascenso.Administracion.Integration.Tests.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Autorizacion;

/// <summary>HU-77 sobre la API real y PostgreSQL de Testcontainers.</summary>
public sealed class AutorizacionApiTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public AutorizacionApiTests(ApiDePrueba api) => _api = api;

    private HttpClient Direccion => _api.ClienteDe("Direccion");
    private HttpClient Interno => _api.ClienteDeServicio();

    [Fact]
    public async Task CA_77_2_Y_CA_76_1_ElPermisoDelTipoDecideLaOperacionDesdeLaSiguiente()
    {
        var tipo = await CrearTipo("Gestor del calendario", Permisos.GestionarCalendario);
        var gestor = await CrearUsuario("calendario@fundacion.test", tipo);
        var cliente = _api.ClienteDe(TipoDeUsuario.RolPersonalInterno, sujeto: gestor);

        (await cliente.PostAsJsonAsync("api/calendario/periodos", new { codigo = "2030-1", fechaInicio = "2030-02-01", fechaFin = "2030-07-31" }))
            .StatusCode.Should().Be(HttpStatusCode.OK);

        (await Direccion.PutAsJsonAsync($"api/identidad/tipos-de-usuario/{tipo}/permisos", new { permisos = new[] { Permisos.ExportarReportes } }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var negado = await cliente.PostAsJsonAsync("api/calendario/periodos", new { codigo = "2030-2", fechaInicio = "2030-08-01", fechaFin = "2030-12-31" });
        negado.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await negado.Content.ReadAsStringAsync()).Should().Contain(Decision.MensajeUniforme);
        (await Denegados(gestor)).Should().ContainSingle().Which.Operacion.Should().Be(Permisos.GestionarCalendario);
    }

    [Fact]
    public async Task Autorizacion_DireccionDesactivadaConTokenVigente_QuedaFuera()
    {
        await CrearUsuario("dir-permanente@fundacion.test", TipoDeUsuario.Direccion); // no es la última Dirección
        var direccion = await CrearUsuario("dir-temporal@fundacion.test", TipoDeUsuario.Direccion);
        var cliente = _api.ClienteDe(TipoDeUsuario.Direccion, sujeto: direccion);
        (await cliente.GetAsync("api/identidad/usuarios")).StatusCode.Should().Be(HttpStatusCode.OK);

        (await Direccion.PostAsJsonAsync($"api/identidad/usuarios/{direccion}/desactivar", new { motivo = "fin de gestión" }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        (await cliente.GetAsync("api/identidad/usuarios")).StatusCode.Should().Be(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Contexto_UsuarioActivo_TraePermisosAlcanceYConflictos()
    {
        var programa = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var coordinador = await CrearUsuario("coord-contexto@fundacion.test", TipoDeUsuario.Coordinador, TipoDeAlcance.Programas, programa);
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
            db.ConflictosDeInteres.Add(ConflictoDeInteres.Declarar(new UsuarioId(coordinador), RolDelPersonal.Coordinador,
                new PersonaId(postulante), CausaDeConflicto.Parentesco, "Es mi sobrino.", null, DateTimeOffset.UtcNow).Valor);
            await db.SaveChangesAsync();
        }

        var contexto = await Interno.GetFromJsonAsync<ContextoDeAutorizacionDto>($"internos/autorizacion/contexto/{coordinador}", ApiJson.Opciones);

        contexto!.Clase.Should().Be(ClaseDeSujeto.Interno);
        contexto.RequiereSegundoFactor.Should().BeTrue();
        contexto.Permisos.Should().Contain(Permisos.VerificarPostulaciones);
        contexto.Programas.Should().Equal(programa);
        contexto.PersonasConConflicto.Should().Equal(postulante);

        var decision = await Decidir(new
        {
            usuarioId = coordinador, segundoFactor = true, permiso = Permisos.VerificarPostulaciones, programaId = programa,
            personaId = postulante, sensible = true, servicio = "Postulaciones"
        });
        decision.Should().Be(new DecisionDto(false, Decision.MensajeUniforme, false));
        (await Denegados(coordinador)).Single().Motivo.Should().Be(MotivoDeDenegacion.ConflictoDeInteres);
    }

    [Fact]
    public async Task CA_77_1_UnBecarioNoVeElCalendarioDeOtraBeca()
    {
        var becario = Guid.NewGuid();
        var otro = new { usuarioId = becario, roles = new[] { "Becario" }, permiso = "VerCalendarioDeDesembolsos", propietarioId = Guid.NewGuid(), sensible = true, servicio = "Desembolsos" };
        var propio = new { usuarioId = becario, roles = new[] { "Becario" }, permiso = "VerCalendarioDeDesembolsos", propietarioId = becario, sensible = true, servicio = "Desembolsos" };

        (await Decidir(otro)).Permitido.Should().BeFalse();
        (await Denegados(becario)).Single().Motivo.Should().Be(MotivoDeDenegacion.DatoAjeno);
        (await Decidir(propio)).Permitido.Should().BeTrue();
    }

    [Fact]
    public async Task CA_77_5_DiezDenegadosEnDiezMinutosAvisanUnaVezALaDireccion()
    {
        var usuario = Guid.NewGuid();
        for (var i = 0; i < 11; i++)
            (await Interno.PostAsJsonAsync("internos/autorizacion/accesos-denegados", new
            {
                usuarioId = usuario, operacion = Permisos.RevocarBecas, motivo = "SinPermiso", servicio = "Desembolsos"
            })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var alertas = (await db.Outbox.Where(m => m.Tipo == nameof(AccesosDenegadosRepetidos)).ToListAsync())
            .Where(m => m.Contenido.Contains(usuario.ToString())).ToList();
        alertas.Should().ContainSingle().Which.Contenido.Should().Contain("\"cantidad\": 10");
    }

    [Fact]
    public async Task UsuarioInternoConAlcanceTodos_ElContextoDevuelveAlcanceTodosEnJson()
    {
        var usuario = await CrearUsuario($"alcance-todos-{Guid.NewGuid():N}@fundacion.test",
            TipoDeUsuario.Coordinador, TipoDeAlcance.Todos);

        using var respuesta = await Interno.GetAsync($"internos/autorizacion/contexto/{usuario}");
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("alcance").GetString().Should().Be("Todos");
    }

    [Fact]
    public async Task PersonalBaseSinAltaConPermitirPersonalSinAlta_ElContextoDevuelveAlcanceTodosEnJson()
    {
        var usuario = Guid.NewGuid();

        using var respuesta = await Interno.GetAsync($"internos/autorizacion/contexto/{usuario}?roles=Coordinador");
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        using var documento = JsonDocument.Parse(await respuesta.Content.ReadAsStringAsync());
        documento.RootElement.GetProperty("alcance").GetString().Should().Be("Todos");
    }

    private async Task<DecisionDto> Decidir(object solicitud)
    {
        var respuesta = await Interno.PostAsJsonAsync("internos/autorizacion/decidir", solicitud);
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<DecisionDto>(ApiJson.Opciones))!;
    }

    private async Task<List<AccesoDenegadoRegistrado>> Denegados(Guid usuario)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        return await alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>().AccesosDenegados.AsNoTracking()
            .Where(a => a.UsuarioId == new UsuarioId(usuario)).ToListAsync();
    }

    private async Task<string> CrearTipo(string nombre, params string[] permisos)
    {
        var respuesta = await Direccion.PostAsJsonAsync("api/identidad/tipos-de-usuario", new { nombre, permisos });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<TipoDeUsuarioDto>(ApiJson.Opciones))!.Codigo;
    }

    private async Task<Guid> CrearUsuario(string correo, string tipo, TipoDeAlcance alcance = TipoDeAlcance.Todos, params Guid[] programas)
    {
        var respuesta = await Direccion.PostAsJsonAsync("api/identidad/usuarios",
            new AltaDeUsuarioSolicitudPrueba("Persona de prueba", correo, tipo, alcance, programas, false, null));
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<UsuarioDto>(ApiJson.Opciones))!.Id;
    }
}

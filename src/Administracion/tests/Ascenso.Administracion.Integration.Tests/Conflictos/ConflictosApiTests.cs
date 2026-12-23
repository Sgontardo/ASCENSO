using System.Net;
using System.Net.Http.Json;
using Ascenso.Administracion.Application.Conflictos;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Infrastructure.Mensajeria;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Ascenso.Administracion.Integration.Tests.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Conflictos;

/// <summary>
/// HU-79 de punta a punta: API → MediatR → agregados → EF Core → PostgreSQL, con bitácora y outbox, el contrato
/// que consume Evaluación y la consolidación de los conflictos del comité que llegan por evento.
/// </summary>
public sealed class ConflictosApiTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public ConflictosApiTests(ApiDePrueba api) => _api = api;

    private static object Declaracion(Guid postulante, bool confirmado = true, string explicacion = "Es mi sobrino.") =>
        new { postulanteId = postulante, causa = "Parentesco", explicacion, confirmado };

    private async Task<bool> TieneConflicto(Guid declarante, Guid postulante) =>
        (await _api.ClienteDeServicio().GetFromJsonAsync<TieneConflictoDto>(
            $"api/conflictos-de-interes?declaranteId={declarante}&postulanteId={postulante}", ApiJson.Opciones))!.TieneConflicto;

    [Fact]
    public async Task HU_79_ElCoordinadorDeclara_EvaluacionLoVe_YLaDireccionAsignaUnAlterno()
    {
        var coordinador = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var cliente = _api.ClienteDe("Coordinador", sujeto: coordinador);

        (await TieneConflicto(coordinador, postulante)).Should().BeFalse();

        // Paso 4: sin confirmación no se registra.
        (await cliente.PostAsJsonAsync("api/conflictos-de-interes", Declaracion(postulante, confirmado: false)))
            .StatusCode.Should().Be(HttpStatusCode.BadRequest);

        var respuesta = await cliente.PostAsJsonAsync("api/conflictos-de-interes", Declaracion(postulante));
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK);
        var declarado = (await respuesta.Content.ReadFromJsonAsync<ConflictoDeclaradoDto>(ApiJson.Opciones))!;

        // Contrato de Evaluación (HU-22 RD-93).
        (await TieneConflicto(coordinador, postulante)).Should().BeTrue();

        // FA-4: un segundo intento informa que ya existe.
        var repetido = await cliente.PostAsJsonAsync("api/conflictos-de-interes", Declaracion(postulante));
        repetido.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await repetido.Content.ReadAsStringAsync()).Should().Contain("Conflictos.YaDeclarado");

        // Mis conflictos.
        var mios = await cliente.GetFromJsonAsync<List<ConflictoDto>>("api/conflictos-de-interes/mios", ApiJson.Opciones);
        mios.Should().ContainSingle().Which.PostulanteId.Should().Be(postulante);

        // Bitácora y outbox en la misma transacción; la explicación no viaja en el evento.
        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
            var mensaje = (await db.Outbox.AsNoTracking().Where(o => o.Tipo == nameof(ConflictoDeInteresDeclarado)).ToListAsync())
                .Single(o => o.Contenido.Contains(declarado.ConflictoId.ToString()));
            mensaje.Contenido.Should().Contain("\"declaranteId\"").And.Contain("\"postulanteId\"").And.NotContain("sobrino");
            (await db.Bitacora.AsNoTracking().AnyAsync(b => b.EventoId == mensaje.Id && b.ActorId == coordinador)).Should().BeTrue();
        }

        // Paso 6: la Dirección ve la reasignación pendiente y asigna un alterno activo.
        var direccion = _api.ClienteDe("Direccion");
        var pendientes = await direccion.GetFromJsonAsync<List<ResponsableAlternoDto>>(
            "api/conflictos-de-interes/reasignaciones?estado=PendienteDeAsignacion", ApiJson.Opciones);
        pendientes.Should().Contain(r => r.Id == declarado.ResponsableAlternoId);

        (await _api.ClienteDe("Coordinador").PutAsJsonAsync(
                $"api/conflictos-de-interes/reasignaciones/{declarado.ResponsableAlternoId}/alterno",
                new { alternoId = ApiDePrueba.CoordinadorActivo }))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await direccion.PutAsJsonAsync($"api/conflictos-de-interes/reasignaciones/{declarado.ResponsableAlternoId}/alterno",
                new { alternoId = Guid.NewGuid() })) // no está en el directorio
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await direccion.PutAsJsonAsync($"api/conflictos-de-interes/reasignaciones/{declarado.ResponsableAlternoId}/alterno",
                new { alternoId = ApiDePrueba.CoordinadorActivo }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var asignadas = await direccion.GetFromJsonAsync<List<ResponsableAlternoDto>>(
            "api/conflictos-de-interes/reasignaciones?estado=Asignado", ApiJson.Opciones);
        asignadas.Should().Contain(r => r.Id == declarado.ResponsableAlternoId && r.AlternoId == ApiDePrueba.CoordinadorActivo);
    }

    [Fact]
    public async Task HU_79_FA_2_SiDeclaraLaDireccion_ElAlternoEsOtroUsuarioDeDireccion()
    {
        var direccionConConflicto = _api.ClienteDe("Direccion");
        var declarado = (await (await direccionConConflicto.PostAsJsonAsync("api/conflictos-de-interes", Declaracion(Guid.NewGuid())))
            .Content.ReadFromJsonAsync<ConflictoDeclaradoDto>(ApiJson.Opciones))!;
        var ruta = $"api/conflictos-de-interes/reasignaciones/{declarado.ResponsableAlternoId}/alterno";
        var otraDireccion = _api.ClienteDe("Direccion");

        (await otraDireccion.PutAsJsonAsync(ruta, new { alternoId = ApiDePrueba.CoordinadorActivo }))
            .StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        (await otraDireccion.PutAsJsonAsync(ruta, new { alternoId = ApiDePrueba.DireccionActiva }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
    }

    [Fact]
    public async Task Declarar_RolQueNoDecide_SeRechaza()
    {
        (await _api.CreateClient().PostAsJsonAsync("api/conflictos-de-interes", Declaracion(Guid.NewGuid())))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);
        (await _api.ClienteDe("MiembroDelComite").PostAsJsonAsync("api/conflictos-de-interes", Declaracion(Guid.NewGuid())))
            .StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await _api.ClienteDe("Direccion", conSegundoFactor: false).GetAsync("api/conflictos-de-interes/reasignaciones"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized, "sin segundo factor se lleva a la verificación (HU-74)");
    }

    [Fact]
    public async Task HU_79_FA_5_ElConflictoDelComiteQuePublicaEvaluacionSeConsolida()
    {
        var evaluador = Guid.NewGuid();
        var postulante = Guid.NewGuid();
        var sobre = new
        {
            eventoId = Guid.NewGuid(),
            tipo = "ConflictoDeInteresDeclarado",
            origen = "Ascenso.Evaluacion",
            ocurridoEn = DateTimeOffset.UtcNow.AddMinutes(-5),
            correlacion = "prueba-hu79",
            contenido = new
            {
                evaluacionId = Guid.NewGuid(), programaId = Guid.NewGuid(), cicloId = Guid.NewGuid(),
                postulacionId = Guid.NewGuid(), postulanteId = postulante, evaluadorId = evaluador,
                causa = "RelacionAcademica", explicacion = "Fue mi tesista.", ocurridoEn = DateTimeOffset.UtcNow.AddMinutes(-5)
            }
        };

        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await TieneConflicto(evaluador, postulante)).Should().BeFalse(); // todavía en la bandeja

        var procesador = _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>();
        (await procesador.ProcesarPendientes()).Should().BeGreaterThan(0);
        (await TieneConflicto(evaluador, postulante)).Should().BeTrue();

        // Reentrega del mismo evento: la bandeja lo descarta; un evento nuevo con la misma pareja no duplica.
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", new { eventoId = Guid.NewGuid(), sobre.tipo, sobre.origen,
            sobre.ocurridoEn, sobre.correlacion, sobre.contenido })).StatusCode.Should().Be(HttpStatusCode.OK);
        await procesador.ProcesarPendientes();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        (await db.ConflictosDeInteres.CountAsync(c => c.PostulanteId == new Ascenso.Administracion.Domain.Comun.PersonaId(postulante)))
            .Should().Be(1);
        (await db.EventosRecibidos.CountAsync(e => e.ProcesadoEn == null)).Should().Be(0);
        (await db.ResponsablesAlternos.AnyAsync(r => r.PostulanteId == new Ascenso.Administracion.Domain.Comun.PersonaId(postulante)))
            .Should().BeFalse(); // el comité lo reasigna Evaluación
    }

    [Fact]
    public async Task HU_79_TipoPersonalizadoPersonalInterno_ConDeclararConflictoY2FA_DeclaraYConsultaSusConflictos()
    {
        var tipo = await CrearTipo($"Analista conflictos {Guid.NewGuid():N}", Permisos.DeclararConflictoDeInteres);
        var usuario = await CrearUsuario($"conflictos-{Guid.NewGuid():N}@fundacion.test", tipo);
        var cliente = _api.ClienteDe(TipoDeUsuario.RolPersonalInterno, sujeto: usuario.Id);
        var postulante = Guid.NewGuid();

        var respuesta = await cliente.PostAsJsonAsync("api/conflictos-de-interes", Declaracion(postulante));
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        var declarado = (await respuesta.Content.ReadFromJsonAsync<ConflictoDeclaradoDto>(ApiJson.Opciones))!;
        declarado.ResponsableAlternoId.Should().NotBeNull();

        var mios = await cliente.GetFromJsonAsync<List<ConflictoDto>>("api/conflictos-de-interes/mios", ApiJson.Opciones);
        mios.Should().ContainSingle(c => c.PostulanteId == postulante && c.RolDelDeclarante == RolDelPersonal.Coordinador);
        (await TieneConflicto(usuario.Id, postulante)).Should().BeTrue("Evaluación ve el conflicto por el contrato abierto");

        (await _api.ClienteDe(TipoDeUsuario.RolPersonalInterno, conSegundoFactor: false, sujeto: usuario.Id)
                .PostAsJsonAsync("api/conflictos-de-interes", Declaracion(Guid.NewGuid())))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized, "sin segundo factor no opera (RN-12)");
    }

    [Fact]
    public async Task HU_76_CoordinadorSinDeclararConflicto_Recibe403YAccesoDenegadoDesdeLaSiguienteOperacion()
    {
        var direccion = _api.ClienteDe("Direccion");
        var coordinador = await CrearUsuario($"coord-conflictos-{Guid.NewGuid():N}@fundacion.test", TipoDeUsuario.Coordinador);
        var cliente = _api.ClienteDe(TipoDeUsuario.Coordinador, sujeto: coordinador.Id);
        (await cliente.PostAsJsonAsync("api/conflictos-de-interes", Declaracion(Guid.NewGuid())))
            .StatusCode.Should().Be(HttpStatusCode.OK, "con su permiso inicial puede declarar");

        var original = (await direccion.GetFromJsonAsync<TipoDeUsuarioDto>(
            $"api/identidad/tipos-de-usuario/{TipoDeUsuario.Coordinador}", ApiJson.Opciones))!.Permisos;
        var sinPermiso = original.Where(p => p != Permisos.DeclararConflictoDeInteres).ToArray();
        try
        {
            (await direccion.PutAsJsonAsync($"api/identidad/tipos-de-usuario/{TipoDeUsuario.Coordinador}/permisos",
                    new { permisos = sinPermiso }))
                .StatusCode.Should().Be(HttpStatusCode.NoContent);

            var negado = await cliente.PostAsJsonAsync("api/conflictos-de-interes", Declaracion(Guid.NewGuid()));
            negado.StatusCode.Should().Be(HttpStatusCode.Forbidden);
            var cuerpo = await negado.Content.ReadAsStringAsync();
            cuerpo.Should().Contain("General.AccesoDenegado").And.Contain(Decision.MensajeUniforme);

            await using var alcance = _api.Services.CreateAsyncScope();
            var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
            (await db.AccesosDenegados.AsNoTracking()
                    .Where(a => a.UsuarioId == new UsuarioId(coordinador.Id)).ToListAsync())
                .Should().Contain(a => a.Operacion == Permisos.DeclararConflictoDeInteres
                    && a.Motivo == MotivoDeDenegacion.SinPermiso);
            (await db.Bitacora.AsNoTracking().Where(b => b.Evento == nameof(AccesoDenegado)).ToListAsync())
                .Should().Contain(b => b.Datos.Contains(coordinador.Id.ToString()));
        }
        finally
        {
            var restauracion = await direccion.PutAsJsonAsync(
                $"api/identidad/tipos-de-usuario/{TipoDeUsuario.Coordinador}/permisos", new { permisos = original });
            restauracion.StatusCode.Should().Be(HttpStatusCode.NoContent);
        }
    }

    [Fact]
    public async Task HU_77_SinGestionarUsuarios_LasReasignacionesResponden403YAccesoDenegado()
    {
        var coordinador = await CrearUsuario($"coord-reasig-{Guid.NewGuid():N}@fundacion.test", TipoDeUsuario.Coordinador);
        var cliente = _api.ClienteDe(TipoDeUsuario.Coordinador, sujeto: coordinador.Id);

        var lista = await cliente.GetAsync("api/conflictos-de-interes/reasignaciones");
        lista.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await lista.Content.ReadAsStringAsync()).Should().Contain(Decision.MensajeUniforme);

        var asignar = await cliente.PutAsJsonAsync(
            $"api/conflictos-de-interes/reasignaciones/{Guid.NewGuid()}/alterno",
            new { alternoId = ApiDePrueba.CoordinadorActivo });
        asignar.StatusCode.Should().Be(HttpStatusCode.Forbidden);
        (await asignar.Content.ReadAsStringAsync()).Should().Contain(Decision.MensajeUniforme);

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var denegados = await db.AccesosDenegados.AsNoTracking()
            .Where(a => a.UsuarioId == new UsuarioId(coordinador.Id)).ToListAsync();
        denegados.Where(a => a.Operacion == Permisos.GestionarUsuarios && a.Motivo == MotivoDeDenegacion.SinPermiso)
            .Should().HaveCount(2);
        (await db.Bitacora.AsNoTracking().Where(b => b.Evento == nameof(AccesoDenegado)).ToListAsync())
            .Should().Contain(b => b.Datos.Contains(coordinador.Id.ToString()));
    }

    [Fact]
    public async Task HU_77_TipoPersonalizadoConGestionarUsuariosY2FA_AccedeYAsignaReasignaciones()
    {
        var declarante = await CrearUsuario($"coord-declara-{Guid.NewGuid():N}@fundacion.test", TipoDeUsuario.Coordinador);
        var declarado = (await (await _api.ClienteDe(TipoDeUsuario.Coordinador, sujeto: declarante.Id)
                .PostAsJsonAsync("api/conflictos-de-interes", Declaracion(Guid.NewGuid())))
            .Content.ReadFromJsonAsync<ConflictoDeclaradoDto>(ApiJson.Opciones))!;

        var tipo = await CrearTipo($"Gestor reasignaciones {Guid.NewGuid():N}", Permisos.GestionarUsuarios);
        var gestor = await CrearUsuario($"gestor-reasignaciones-{Guid.NewGuid():N}@fundacion.test", tipo);
        var cliente = _api.ClienteDe(TipoDeUsuario.RolPersonalInterno, sujeto: gestor.Id);

        var pendientes = await cliente.GetFromJsonAsync<List<ResponsableAlternoDto>>(
            "api/conflictos-de-interes/reasignaciones?estado=PendienteDeAsignacion", ApiJson.Opciones);
        pendientes.Should().Contain(r => r.Id == declarado.ResponsableAlternoId);

        (await cliente.PutAsJsonAsync($"api/conflictos-de-interes/reasignaciones/{declarado.ResponsableAlternoId}/alterno",
                new { alternoId = ApiDePrueba.CoordinadorActivo }))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);

        var asignadas = await cliente.GetFromJsonAsync<List<ResponsableAlternoDto>>(
            "api/conflictos-de-interes/reasignaciones?estado=Asignado", ApiJson.Opciones);
        asignadas.Should().Contain(r => r.Id == declarado.ResponsableAlternoId && r.AlternoId == ApiDePrueba.CoordinadorActivo);
    }

    private async Task<string> CrearTipo(string nombre, params string[] permisos)
    {
        var respuesta = await _api.ClienteDe("Direccion").PostAsJsonAsync("api/identidad/tipos-de-usuario",
            new { nombre, permisos });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<TipoDeUsuarioDto>(ApiJson.Opciones))!.Codigo;
    }

    private async Task<UsuarioDto> CrearUsuario(string correo, string tipo)
    {
        var respuesta = await _api.ClienteDe("Direccion").PostAsJsonAsync("api/identidad/usuarios",
            new AltaDeUsuarioSolicitudPrueba("Persona de prueba", correo, tipo, TipoDeAlcance.Todos, Array.Empty<Guid>(), false, null));
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        return (await respuesta.Content.ReadFromJsonAsync<UsuarioDto>(ApiJson.Opciones))!;
    }
}

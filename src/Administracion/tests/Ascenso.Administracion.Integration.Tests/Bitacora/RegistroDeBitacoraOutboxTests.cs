using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Ascenso.Administracion.Application.Usuarios;
using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Calendario;
using Ascenso.Administracion.Domain.Usuarios;
using Ascenso.Administracion.Domain.Verificacion;
using Ascenso.Administracion.Infrastructure.Persistencia;
using Ascenso.Administracion.Integration.Tests.Apoyo;
using Ascenso.Administracion.Integration.Tests.Usuarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Administracion.Integration.Tests.Bitacora;

/// <summary>
/// HU-70/HU-71: cada evento de dominio confirmado en Administración encola en el outbox su RegistroDeBitacora
/// (contrato §10.1) en la misma transacción, con el eventoId de origen y sin datos prohibidos (RD-25).
/// </summary>
public sealed class RegistroDeBitacoraOutboxTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public RegistroDeBitacoraOutboxTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task Outbox_EventoDeDominioConfirmado_EncolaRegistroDeBitacoraConElEventoIdDeOrigen()
    {
        var direccionId = Guid.NewGuid();
        var cliente = _api.ClienteDe("Direccion", sujeto: direccionId);
        const string codigo = "2032-1";

        var respuesta = await cliente.PostAsJsonAsync("api/calendario/periodos",
            new { codigo, fechaInicio = "2032-02-01", fechaFin = "2032-07-31" });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var registroLocal = (await db.Bitacora.AsNoTracking()
            .Where(b => b.Evento == nameof(PeriodoAcademicoCreado)).ToListAsync())
            .Should().ContainSingle().Subject;
        var dominio = (await db.Outbox.AsNoTracking()
            .Where(o => o.Tipo == nameof(PeriodoAcademicoCreado)).ToListAsync())
            .Should().ContainSingle().Subject;
        dominio.Id.Should().Be(registroLocal.EventoId);

        var mensajes = await db.Outbox.AsNoTracking().Where(o => o.Tipo == "RegistroDeBitacora").ToListAsync();
        var registro = mensajes.Should().ContainSingle(m =>
            m.Contenido.Contains(registroLocal.EventoId.ToString())).Subject;
        registro.Id.Should().NotBe(dominio.Id, "el mensaje de RegistroDeBitacora usa un id propio de outbox");
        registro.OcurridoEn.Should().Be(dominio.OcurridoEn);

        using var documento = JsonDocument.Parse(registro.Contenido);
        var raiz = documento.RootElement;
        raiz.GetProperty("eventoId").GetGuid().Should().Be(registroLocal.EventoId);
        raiz.GetProperty("evento").GetString().Should().Be(nameof(PeriodoAcademicoCreado));
        raiz.GetProperty("agregado").GetString().Should().Be(nameof(CalendarioAcademico));
        raiz.GetProperty("actorId").GetGuid().Should().Be(direccionId);
        raiz.GetProperty("actorRol").GetString().Should().Be("Direccion");
        raiz.GetProperty("ocurridoEn").GetDateTimeOffset().Should().BeCloseTo(registroLocal.OcurridoEn, TimeSpan.FromMilliseconds(1));
        var datos = raiz.GetProperty("datos");
        var datosJson = datos.ValueKind == JsonValueKind.String ? datos.GetString()! : datos.GetRawText();
        datosJson.Should().Contain(codigo);
    }

    [Fact]
    public async Task Outbox_EmisionDeOtp_EncolaRegistroSinElCodigoEnClaro()
    {
        var actor = Guid.NewGuid();
        var cliente = _api.ClienteDe("Integracion", conSegundoFactor: false);
        var respuesta = await cliente.PostAsJsonAsync("api/identidad/otp/emitir",
            new { actorId = actor, operacion = "ConfirmarDesembolso", huella = "huella-bitacora" });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());
        var codigo = _api.Codigos.UltimoPara($"{actor}@ascenso.local");
        codigo.Should().HaveLength(6);

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var registros = (await db.Outbox.AsNoTracking().Where(o => o.Tipo == "RegistroDeBitacora").ToListAsync())
            .Where(o => o.Contenido.Contains(actor.ToString())).ToList();
        registros.Should().Contain(o => o.Contenido.Contains(nameof(CodigoDeVerificacionEmitido)),
            "la emisión del OTP es un evento de dominio confirmado");
        registros.Should().OnlyContain(o => !o.Contenido.Contains(codigo),
            "RD-25: el código en claro no viaja en RegistroDeBitacora");
        var eventosOtp = (await db.Bitacora.AsNoTracking()
                .Where(b => b.Evento == nameof(CodigoDeVerificacionEmitido)).ToListAsync())
            .Where(b => b.Datos.Contains(actor.ToString())).ToList();
        eventosOtp.Should().ContainSingle().Which.Datos.Should().NotContain(codigo);
    }

    [Fact]
    public async Task Outbox_AccesoDenegadoQueInformaOtroServicio_TieneComoActorALaPersonaConSuNombreYRol()
    {
        var alta = await _api.ClienteDe("Direccion").PostAsJsonAsync("api/identidad/usuarios",
            new AltaDeUsuarioSolicitudPrueba("Ana Finanzas", $"ana.{Guid.NewGuid():N}@ascenso.test",
                TipoDeUsuario.AdministradorFinanciero, TipoDeAlcance.Todos, Array.Empty<Guid>(), false, null));
        alta.StatusCode.Should().Be(HttpStatusCode.OK, await alta.Content.ReadAsStringAsync());
        var persona = (await alta.Content.ReadFromJsonAsync<UsuarioDto>(ApiJson.Opciones))!.Id;

        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/autorizacion/accesos-denegados", new
        {
            usuarioId = persona, operacion = "BuscarEnBitacora", motivo = "SinPermiso", servicio = "Reporteria"
        })).StatusCode.Should().Be(HttpStatusCode.NoContent);

        var raiz = await RegistroDe(nameof(AccesoDenegado), persona);
        raiz.GetProperty("actorId").GetGuid().Should().Be(persona, "el acceso lo intentó la persona, no el servicio que lo informa");
        raiz.GetProperty("actorRol").GetString().Should().Be(TipoDeUsuario.AdministradorFinanciero);
        raiz.GetProperty("actorNombre").GetString().Should().Be("Ana Finanzas");
    }

    [Fact]
    public async Task Outbox_OperacionDeUnaPersonaRegistrada_IncluyeSuNombre()
    {
        var direccion = _api.ClienteDe("Direccion");
        var alta = await direccion.PostAsJsonAsync("api/identidad/usuarios",
            new AltaDeUsuarioSolicitudPrueba("Diana Dirección", $"diana.{Guid.NewGuid():N}@ascenso.test",
                TipoDeUsuario.Direccion, TipoDeAlcance.Todos, Array.Empty<Guid>(), false, null));
        alta.StatusCode.Should().Be(HttpStatusCode.OK, await alta.Content.ReadAsStringAsync());
        var diana = (await alta.Content.ReadFromJsonAsync<UsuarioDto>(ApiJson.Opciones))!.Id;

        var respuesta = await _api.ClienteDe("Direccion", sujeto: diana).PostAsJsonAsync("api/identidad/tipos-de-usuario",
            new { nombre = $"Tipo de Diana {Guid.NewGuid():N}", permisos = new[] { "ConsultarBitacora" } });
        respuesta.StatusCode.Should().Be(HttpStatusCode.OK, await respuesta.Content.ReadAsStringAsync());

        var raiz = await RegistroDe(nameof(TipoDeUsuarioCreado), diana);
        raiz.GetProperty("actorNombre").GetString().Should().Be("Diana Dirección");
        raiz.GetProperty("actorRol").GetString().Should().Be("Direccion");
    }

    private async Task<JsonElement> RegistroDe(string evento, Guid actor)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<AdministracionDbContext>();
        var mensaje = (await db.Outbox.AsNoTracking().Where(o => o.Tipo == "RegistroDeBitacora").ToListAsync())
            .Select(o => JsonDocument.Parse(o.Contenido).RootElement)
            .Should().ContainSingle(r => r.GetProperty("evento").GetString() == evento
                                         && r.GetProperty("actorId").GetGuid() == actor).Subject;
        return mensaje;
    }
}

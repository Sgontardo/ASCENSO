using System.Net;
using System.Net.Http.Json;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Mensajeria;
using Ascenso.Comunicaciones.Infrastructure.Notificaciones;
using Ascenso.Comunicaciones.Infrastructure.Persistencia;
using Ascenso.Comunicaciones.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Comunicaciones.Integration.Tests.Notificaciones;

/// <summary>
/// HU-62 de punta a punta: el evento de otra área entra por la bandeja, se procesa en segundo plano, se crea la
/// notificación una sola vez, se envía por correo y el destinatario la ve (y solo él) en su centro de notificaciones.
/// </summary>
public sealed class NotificacionesDeHitosTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public NotificacionesDeHitosTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task UnEventoRepetidoGeneraUnaSolaNotificacionQueSeEnviaYElDestinatarioLaVeYLaMarcaLeida()
    {
        var postulante = Guid.NewGuid();
        var sobre = Sobre("PostulacionRechazada", new { postulanteId = postulante, motivo = "documentación incompleta" });

        await Publicar(sobre);
        await Publicar(sobre); // la bandeja lo descarta
        await ProcesarBandeja();
        await ProcesarBandeja(); // reprocesar no duplica

        await using (var alcance = _api.Services.CreateAsyncScope())
        {
            var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
            var notificaciones = await db.Notificaciones.AsNoTracking().ToListAsync();
            notificaciones.Where(n => n.EventoOrigen.Id == sobre.eventoId).Should().ContainSingle()
                .Which.Destinatario.CuentaId.Valor.Should().Be(postulante);
        }

        var cliente = _api.ClienteDe("Postulante", sujeto: postulante);
        var pagina = await cliente.GetFromJsonAsync<PaginaDeNotificaciones>("api/comunicaciones/notificaciones", ApiJson.Opciones);
        var notificacion = pagina!.Notificaciones.Should().ContainSingle().Subject;
        notificacion.Titulo.Should().Be("Resultado de su postulación");
        notificacion.QueOcurrio.Should().Contain("documentación incompleta");
        notificacion.Enlace.Should().Be("/postulaciones");
        pagina.NoLeidas.Should().Be(1);

        (await cliente.PostAsync($"api/comunicaciones/notificaciones/{notificacion.Id}/leida", null))
            .StatusCode.Should().Be(HttpStatusCode.NoContent);
        pagina = await cliente.GetFromJsonAsync<PaginaDeNotificaciones>("api/comunicaciones/notificaciones", ApiJson.Opciones);
        pagina!.NoLeidas.Should().Be(0);
        pagina.Notificaciones[0].LeidaEn.Should().NotBeNull();
    }

    [Fact]
    public async Task ElCorreoSeEnviaAlDestinatarioConCorreoYUnaFallaDelProveedorQuedaRegistrada()
    {
        var enviado = Sobre("PostulacionRechazada", new { postulanteId = ApiDePrueba.PostulanteConCorreo });
        await Publicar(enviado);
        await ProcesarBandeja();
        await EnviarPendientes();

        var idEnviada = await IdDeLaNotificacionDe(enviado.eventoId);
        _api.Correo.Enviadas.Should().Contain(idEnviada);

        var fallido = Sobre("OfertaExpirada", new { postulanteId = ApiDePrueba.PostulanteConCorreo, programaId = Guid.NewGuid() });
        _api.Correo.Fallar = true;
        try
        {
            await Publicar(fallido);
            await ProcesarBandeja();
            await EnviarPendientes();
        }
        finally
        {
            _api.Correo.Fallar = false;
        }

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var notificaciones = await db.Notificaciones.AsNoTracking().ToListAsync();
        var fallida = notificaciones.Where(n => n.EventoOrigen.Id == fallido.eventoId)
            .Should().ContainSingle(n => n.Destinatario.CuentaId.Valor == ApiDePrueba.PostulanteConCorreo).Subject;
        fallida.Entregas.Should().ContainSingle(e => e.Canal == Canal.Correo)
            .Which.Estado.Should().Be(EstadoDeEntrega.Fallida);
        (await db.Bitacora.AsNoTracking().Where(b => b.Evento.Contains(nameof(NotificacionFallida))).ToListAsync())
            .Should().Contain(b => b.Datos.Contains(fallida.Id.Valor.ToString()));
    }

    [Fact]
    public async Task SinTokenEsNoAutorizadoYUnaNotificacionAjenaNoExiste()
    {
        (await _api.CreateClient().GetAsync("api/comunicaciones/notificaciones"))
            .StatusCode.Should().Be(HttpStatusCode.Unauthorized);

        var duena = Guid.NewGuid();
        var sobre = Sobre("PostulacionRechazada", new { postulanteId = duena });
        await Publicar(sobre);
        await ProcesarBandeja();
        var id = await IdDeLaNotificacionDe(sobre.eventoId);

        var otro = _api.ClienteDe("Postulante");
        (await otro.PostAsync($"api/comunicaciones/notificaciones/{id}/leida", null))
            .StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await otro.GetFromJsonAsync<PaginaDeNotificaciones>("api/comunicaciones/notificaciones", ApiJson.Opciones))!
            .Notificaciones.Should().BeEmpty();
    }

    [Fact]
    public async Task UnEventoIlegibleSeDescartaSinReintentosYUnoDesconocidoSeIgnora()
    {
        var ilegible = Sobre("PostulacionRechazada", new { otroCampo = 1 });
        var desconocido = Sobre("EventoQueNoNotifica", new { valor = 1 });
        await Publicar(ilegible);
        await Publicar(desconocido);
        await ProcesarBandeja();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var recibidos = await db.EventosRecibidos.AsNoTracking()
            .Where(e => e.EventoId == ilegible.eventoId || e.EventoId == desconocido.eventoId).ToListAsync();
        recibidos.Should().HaveCount(2).And.OnlyContain(e => e.ProcesadoEn != null);
        (await db.Notificaciones.AsNoTracking().ToListAsync())
            .Should().NotContain(n => n.EventoOrigen.Id == ilegible.eventoId || n.EventoOrigen.Id == desconocido.eventoId);
    }

    private static SobreDePrueba Sobre(string tipo, object contenido) =>
        new(Guid.NewGuid(), tipo, "Ascenso.Pruebas", DateTimeOffset.UtcNow, "prueba", contenido);

    private async Task Publicar(SobreDePrueba sobre) =>
        (await _api.CreateClient().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);

    private Task ProcesarBandeja() => _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

    private Task EnviarPendientes() => _api.Services.GetRequiredService<TrabajoEnviarNotificaciones>().EnviarPendientes();

    private async Task<Guid> IdDeLaNotificacionDe(Guid eventoId)
    {
        await using var alcance = _api.Services.CreateAsyncScope();
        var notificaciones = await alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>()
            .Notificaciones.AsNoTracking().ToListAsync();
        return notificaciones.Single(n => n.EventoOrigen.Id == eventoId).Id.Valor;
    }

    private sealed record SobreDePrueba(Guid eventoId, string tipo, string origen, DateTimeOffset ocurridoEn, string correlacion, object contenido);
}

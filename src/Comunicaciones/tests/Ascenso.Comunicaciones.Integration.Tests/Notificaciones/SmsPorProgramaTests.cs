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
/// Tarea 1.2 · HU-62 FA-3: un programa habilitado en NOTIFICACIONES_PROGRAMAS_CON_SMS entrega por correo y SMS;
/// si el destinatario no tiene teléfono, falla controlado el SMS sin afectar la plataforma ni el correo.
/// </summary>
public sealed class SmsPorProgramaTests : IClassFixture<ApiDePrueba>
{
    private readonly ApiDePrueba _api;

    public SmsPorProgramaTests(ApiDePrueba api) => _api = api;

    [Fact]
    public async Task ProgramaConSmsHabilitado_EntregaPorCorreoYSmsYQuedaEnLaPlataforma()
    {
        var sobre = Sobre("PostulacionRechazada", new
        {
            postulanteId = ApiDePrueba.PostulanteConCorreo, programaId = ApiDePrueba.ProgramaConSms,
            motivo = "documentación incompleta"
        });

        await Publicar(sobre);
        await ProcesarBandeja();
        await EnviarPendientes();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var notificacion = await db.Notificaciones.AsNoTracking()
            .SingleAsync(n => n.EventoOrigen.Id == sobre.eventoId);

        notificacion.Destinatario.Telefono.Should().Be("+584121234567");
        notificacion.Destinatario.TieneTelefono.Should().BeTrue();
        notificacion.Entregas.Should().ContainSingle(e => e.Canal == Canal.Correo)
            .Which.Estado.Should().Be(EstadoDeEntrega.Enviada);
        notificacion.Entregas.Should().ContainSingle(e => e.Canal == Canal.Sms)
            .Which.Estado.Should().Be(EstadoDeEntrega.Enviada);
        _api.Correo.Enviadas.Should().Contain(notificacion.Id.Valor);
        var envio = _api.Sms.Enviados.Should().ContainSingle(e => e.Telefono == "+584121234567").Subject;
        envio.Mensaje.Should().StartWith("ASCENSO · ").And.Contain("documentación incompleta");
        envio.Mensaje.Length.Should().BeLessOrEqualTo(320);

        var cliente = _api.ClienteDe("Postulante", sujeto: ApiDePrueba.PostulanteConCorreo);
        var pagina = await cliente.GetFromJsonAsync<PaginaDeNotificaciones>("api/comunicaciones/notificaciones", ApiJson.Opciones);
        pagina!.Notificaciones.Should().ContainSingle(n => n.Id == notificacion.Id.Valor);
    }

    [Fact]
    public async Task SinTelefono_ElSmsFallaControladoSinAfectarLaPlataformaNiElCorreo()
    {
        var sobre = Sobre("PostulacionRechazada", new
        {
            postulanteId = ApiDePrueba.PostulanteSinTelefono, programaId = ApiDePrueba.ProgramaConSms,
            motivo = "documentación incompleta"
        });

        await Publicar(sobre);
        await ProcesarBandeja();
        await EnviarPendientes();

        await using var alcance = _api.Services.CreateAsyncScope();
        var db = alcance.ServiceProvider.GetRequiredService<ComunicacionesDbContext>();
        var notificacion = await db.Notificaciones.AsNoTracking()
            .SingleAsync(n => n.EventoOrigen.Id == sobre.eventoId);

        notificacion.Destinatario.Telefono.Should().BeNull();
        notificacion.Destinatario.TieneTelefono.Should().BeFalse();
        notificacion.Entregas.Should().ContainSingle(e => e.Canal == Canal.Correo)
            .Which.Estado.Should().Be(EstadoDeEntrega.Enviada);
        var entregaSms = notificacion.Entregas.Should().ContainSingle(e => e.Canal == Canal.Sms).Subject;
        entregaSms.Estado.Should().Be(EstadoDeEntrega.Fallida);
        entregaSms.Intentos.Should().Be(1);
        entregaSms.UltimoError.Should().NotBeNullOrWhiteSpace();
        _api.Correo.Enviadas.Should().Contain(notificacion.Id.Valor);
        _api.Sms.Enviados.Should().NotContain(e => e.Telefono == ApiDePrueba.PostulanteSinTelefono.ToString());

        var cliente = _api.ClienteDe("Postulante", sujeto: ApiDePrueba.PostulanteSinTelefono);
        var pagina = await cliente.GetFromJsonAsync<PaginaDeNotificaciones>("api/comunicaciones/notificaciones", ApiJson.Opciones);
        pagina!.Notificaciones.Should().ContainSingle(n => n.Id == notificacion.Id.Valor);
    }

    private static SobreDePrueba Sobre(string tipo, object contenido) =>
        new(Guid.NewGuid(), tipo, "Ascenso.Pruebas", DateTimeOffset.UtcNow, "prueba", contenido);

    private async Task Publicar(SobreDePrueba sobre) =>
        (await _api.ClienteDeServicio().PostAsJsonAsync("internos/eventos", sobre)).StatusCode.Should().Be(HttpStatusCode.OK);

    private Task ProcesarBandeja() =>
        _api.Services.GetRequiredService<ProcesadorDeEventosRecibidos>().ProcesarPendientes();

    private Task EnviarPendientes() =>
        _api.Services.GetRequiredService<TrabajoEnviarNotificaciones>().EnviarPendientes();

    private sealed record SobreDePrueba(Guid eventoId, string tipo, string origen, DateTimeOffset ocurridoEn, string correlacion,
        object contenido);
}

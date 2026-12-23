using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;

namespace Ascenso.Comunicaciones.Domain.Tests.Notificaciones;

public class NotificacionTests
{
    internal static readonly DateTimeOffset Ahora = new(2026, 10, 1, 12, 0, 0, TimeSpan.Zero);

    internal static Notificacion Nueva(string? correo = "ana@correo.com", params Canal[] adicionales)
    {
        var destinatario = Destinatario.Crear(UsuarioId.Nuevo(), TipoDeDestinatario.Becario, "Ana", correo).Valor;
        var contenido = ContenidoDeNotificacion.Crear("Se pagó su desembolso.", AccionEsperada.Ninguna, "/becas").Valor;
        var notificacion = Notificacion.Crear("DesembolsoPagado", new ReferenciaDeEvento(Guid.NewGuid(), "DesembolsoPagado", Ahora),
            destinatario, contenido, adicionales, programaId: null, Ahora).Valor;
        notificacion.LimpiarEventos();
        return notificacion;
    }

    [Fact]
    public void NacePendienteConUnaEntregaDeCorreo_YAvisaQueSeCreo()
    {
        var destinatario = Destinatario.Crear(UsuarioId.Nuevo(), TipoDeDestinatario.Postulante, "Ana", "ana@correo.com").Valor;
        var contenido = ContenidoDeNotificacion.Crear("Su postulación fue recibida.", AccionEsperada.Ninguna, "/postulaciones").Valor;

        var notificacion = Notificacion.Crear("PostulacionRecibida", new ReferenciaDeEvento(Guid.NewGuid(), "X", Ahora),
            destinatario, contenido, Array.Empty<Canal>(), null, Ahora).Valor;

        notificacion.Estado.Should().Be(EstadoDeNotificacion.Pendiente);
        notificacion.Entregas.Should().ContainSingle().Which.Canal.Should().Be(Canal.Correo);
        notificacion.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<NotificacionCreada>()
            .Which.DestinatarioId.Should().Be(destinatario.CuentaId);
    }

    [Fact]
    public void FA_3_ConSmsDelProgramaTambienHayEntregaPorSms()
    {
        Nueva(adicionales: Canal.Sms).Entregas.Select(e => e.Canal).Should().BeEquivalentTo(new[] { Canal.Correo, Canal.Sms });
    }

    [Fact]
    public void FA_3_SinTelefonoConservaLaEntregaPorSmsParaValidarlaAlEnviar()
    {
        var notificacion = Nueva(adicionales: Canal.Sms);

        notificacion.Destinatario.Telefono.Should().BeNull();
        notificacion.Entregas.Select(e => e.Canal).Should().BeEquivalentTo(new[] { Canal.Correo, Canal.Sms });
    }

    [Fact]
    public void FA_4_SinCorreoValidoSoloQuedaEnLaPlataforma()
    {
        var notificacion = Nueva(correo: "malo");

        notificacion.Entregas.Should().BeEmpty();
        notificacion.Estado.Should().Be(EstadoDeNotificacion.Pendiente);
    }

    [Fact]
    public void EnvioExitoso_QuedaEnviadaConSuRegistroTecnico()
    {
        var notificacion = Nueva();

        notificacion.RegistrarEnvio(Canal.Correo, Ahora.AddMinutes(1)).EsExito.Should().BeTrue();

        notificacion.Estado.Should().Be(EstadoDeNotificacion.Enviada);
        notificacion.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<NotificacionEnviada>();
    }

    [Fact]
    public void FallaConReintentos_SiguePendienteYEsperaMasEnCadaIntento()
    {
        var notificacion = Nueva();

        notificacion.RegistrarFalla(Canal.Correo, "SMTP caído", 3, Ahora);
        var primera = notificacion.EntregaPor(Canal.Correo)!.ProximoIntentoEn;
        notificacion.RegistrarFalla(Canal.Correo, "SMTP caído", 3, Ahora);

        notificacion.Estado.Should().Be(EstadoDeNotificacion.Pendiente);
        notificacion.EntregaPor(Canal.Correo)!.Intentos.Should().Be(2);
        notificacion.EntregaPor(Canal.Correo)!.ProximoIntentoEn.Should().BeAfter(primera!.Value);
        notificacion.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void CA_62_3_TerceraFalla_QuedaFallidaConElErrorYSuRegistro()
    {
        var notificacion = Nueva();

        for (var i = 0; i < 3; i++)
            notificacion.RegistrarFalla(Canal.Correo, "buzón inexistente", 3, Ahora);

        notificacion.Estado.Should().Be(EstadoDeNotificacion.Fallida);
        notificacion.EntregaPor(Canal.Correo)!.UltimoError.Should().Be("buzón inexistente");
        notificacion.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<NotificacionFallida>()
            .Which.Intentos.Should().Be(3);
        notificacion.RegistrarEnvio(Canal.Correo, Ahora).Error.Should().Be(NotificacionesErrors.EntregaYaTerminada);
    }

    [Fact]
    public void ConMaximoConfiguradoEn5_TrasTresFallasSiguePendiente()
    {
        var notificacion = Nueva();

        for (var i = 0; i < 3; i++)
            notificacion.RegistrarFalla(Canal.Correo, "error", 5, Ahora);

        notificacion.Estado.Should().Be(EstadoDeNotificacion.Pendiente);
    }

    [Fact]
    public void AbrirlaLaDejaLeida_TambienDesdeFallida_EsIdempotente()
    {
        var notificacion = Nueva();
        for (var i = 0; i < 3; i++)
            notificacion.RegistrarFalla(Canal.Correo, "error", 3, Ahora);

        notificacion.MarcarLeida(notificacion.Destinatario.CuentaId, Ahora.AddHours(1));
        notificacion.MarcarLeida(notificacion.Destinatario.CuentaId, Ahora.AddHours(2));

        notificacion.Estado.Should().Be(EstadoDeNotificacion.Leida);
        notificacion.LeidaEn.Should().Be(Ahora.AddHours(1));
    }

    [Fact]
    public void MarcarLeida_OtroUsuario_SeRechaza()
    {
        var notificacion = Nueva();

        notificacion.MarcarLeida(UsuarioId.Nuevo(), Ahora).Error.Should().Be(NotificacionesErrors.NotificacionNoEncontrado);
        notificacion.LeidaEn.Should().BeNull();
    }
}

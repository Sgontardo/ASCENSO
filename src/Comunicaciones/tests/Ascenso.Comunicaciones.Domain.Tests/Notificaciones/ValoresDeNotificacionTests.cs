using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;

namespace Ascenso.Comunicaciones.Domain.Tests.Notificaciones;

public class ValoresDeNotificacionTests
{
    [Theory]
    [InlineData("ana@correo.com", "ana@correo.com")]
    [InlineData("  ana@correo.com ", "ana@correo.com")]
    [InlineData("no-es-correo", null)]
    [InlineData("ana@sin-dominio", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void Destinatario_DescartaElCorreoInvalido(string? correo, string? esperado)
    {
        var destinatario = Destinatario.Crear(UsuarioId.Nuevo(), TipoDeDestinatario.Postulante, "Ana", correo).Valor;

        destinatario.Correo.Should().Be(esperado);
        destinatario.TieneCorreo.Should().Be(esperado is not null);
    }

    [Fact]
    public void Destinatario_NecesitaCuenta()
    {
        Destinatario.Crear(new UsuarioId(Guid.Empty), TipoDeDestinatario.Becario, "Ana", null).Error
            .Should().Be(NotificacionesErrors.DestinatarioRequerido);
    }

    [Theory]
    [InlineData("+58 (412) 123-4567", "+584121234567")]
    [InlineData(" 0412-123 45 67 ", "04121234567")]
    [InlineData("+1 (809) 555-0101", "+18095550101")]
    [InlineData("1234567", "1234567")]
    [InlineData("+12345678901234567890", "+12345678901234567890")]
    public void Destinatario_NormalizaElTelefonoValido(string telefono, string esperado)
    {
        var destinatario = Destinatario.Crear(UsuarioId.Nuevo(), TipoDeDestinatario.Postulante, "Ana", null, telefono).Valor;

        destinatario.Telefono.Should().Be(esperado);
        destinatario.TieneTelefono.Should().BeTrue();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("123456")]
    [InlineData("+123456789012345678901")]
    [InlineData("no-es-telefono")]
    [InlineData("0412#1234567")]
    [InlineData("++584121234567")]
    [InlineData("58412+1234567")]
    public void Destinatario_DescartaElTelefonoInvalido(string? telefono)
    {
        var destinatario = Destinatario.Crear(UsuarioId.Nuevo(), TipoDeDestinatario.Postulante, "Ana", null, telefono).Valor;

        destinatario.Telefono.Should().BeNull();
        destinatario.TieneTelefono.Should().BeFalse();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("ninguna")]
    public void AccionEsperada_SinDescripcionEsNingunaExplicita(string? descripcion)
    {
        AccionEsperada.Crear(descripcion).Valor.Should().Be(AccionEsperada.Ninguna);
        AccionEsperada.Ninguna.Descripcion.Should().Be("Ninguna");
    }

    [Fact]
    public void RD_27_ConFechaLimiteLaAccionNoPuedeSerNinguna()
    {
        AccionEsperada.Crear("Ninguna", DateTimeOffset.UtcNow).Error.Should().Be(NotificacionesErrors.AccionConFechaSinDescripcion);
        AccionEsperada.Crear("Reemplace el documento", DateTimeOffset.UtcNow).EsExito.Should().BeTrue();
    }

    [Fact]
    public void I_N1_ElContenidoDiceQueOcurrioYEnlazaAUnaPantalla()
    {
        ContenidoDeNotificacion.Crear(" ", AccionEsperada.Ninguna, "/becas").Error.Should().Be(NotificacionesErrors.QueOcurrioRequerido);
        ContenidoDeNotificacion.Crear("Se pagó su desembolso.", AccionEsperada.Ninguna, "https://otro.sitio").Error
            .Should().Be(NotificacionesErrors.EnlaceInvalido);
        ContenidoDeNotificacion.Crear("Se pagó su desembolso.", AccionEsperada.Ninguna, "/becas").EsExito.Should().BeTrue();
    }
}

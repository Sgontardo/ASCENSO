using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Cuentas;
using Ascenso.Administracion.Domain.Usuarios;

namespace Ascenso.Administracion.Domain.Tests.Cuentas;

public class CuentaTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 7, 10, 0, 0, TimeSpan.Zero);

    private static Cuenta Nueva() => Cuenta.Crear(UsuarioId.Nuevo(), Correo.Crear("ana@prueba.test").Valor, "Ana", Ahora);

    [Fact]
    public void Crear_QuedaPendienteDeVerificacionConRolPostulante()
    {
        var cuenta = Nueva();
        cuenta.Estado.Should().Be(EstadoDeCuenta.PendienteDeVerificacion);
        cuenta.Roles.Should().Equal("Postulante");
        cuenta.AceptoTratamientoDeDatosEn.Should().Be(Ahora);
        cuenta.EventosPendientes.Should().ContainSingle(e => e is CuentaCreada);
    }

    [Theory]
    [InlineData("corta1")]              // FA-2: menos de 10
    [InlineData("soloLetrasSinNumero")]
    [InlineData("1234567890")]
    [InlineData(null)]
    public void ValidarSolicitud_RechazaContrasenasDebilesConLaPolitica(string? contrasena) =>
        Cuenta.ValidarSolicitud("Ana", "ana@prueba.test", contrasena, true).Error.Should().Be(CuentasErrors.ContrasenaDebil);

    [Fact]
    public void ValidarSolicitud_SinAceptarElTratamientoDeDatos_NoCreaLaCuenta() =>
        Cuenta.ValidarSolicitud("Ana", "ana@prueba.test", "clave12345a", false).Error.Should().Be(CuentasErrors.TratamientoDeDatosNoAceptado);

    [Fact]
    public void ValidarSolicitud_ConTodoBien_DevuelveNombreYCorreoLimpios()
    {
        var (nombre, correo) = Cuenta.ValidarSolicitud("  Ana  ", " Ana@Prueba.test ", "clave12345a", true).Valor;
        nombre.Should().Be("Ana");
        correo.Valor.Should().Be("ana@prueba.test");
    }

    [Fact]
    public void VerificarCorreo_ActivaLaCuentaUnaSolaVez()
    {
        var cuenta = Nueva();
        cuenta.VerificarCorreo(Ahora.AddHours(1));
        cuenta.VerificarCorreo(Ahora.AddHours(2));
        cuenta.Estado.Should().Be(EstadoDeCuenta.Activa);
        cuenta.VerificadaEn.Should().Be(Ahora.AddHours(1));
        cuenta.EventosPendientes.OfType<CorreoVerificado>().Should().ContainSingle();
    }

    [Fact]
    public void Bloquear_RegistraUnaVezPorBloqueoYDeNuevoCuandoTermino()
    {
        var cuenta = Nueva();
        cuenta.Bloquear(Ahora.AddMinutes(15), Ahora).Should().BeTrue();
        cuenta.Bloquear(Ahora.AddMinutes(16), Ahora.AddMinutes(1)).Should().BeFalse("es el mismo bloqueo");
        cuenta.Bloquear(Ahora.AddMinutes(40), Ahora.AddMinutes(25)).Should().BeTrue("el anterior ya terminó");
        cuenta.EventosPendientes.OfType<CuentaBloqueada>().Should().HaveCount(2);
    }

    [Fact]
    public void AsignarRolBecario_EsIdempotenteYConservaPostulante()
    {
        var cuenta = Nueva();
        cuenta.AsignarRolBecario(Ahora).Should().BeTrue();
        cuenta.AsignarRolBecario(Ahora).Should().BeFalse();
        cuenta.Roles.Should().Equal("Postulante", "Becario");
        cuenta.EventosPendientes.OfType<RolDeBecarioAsignado>().Should().ContainSingle();
    }
}

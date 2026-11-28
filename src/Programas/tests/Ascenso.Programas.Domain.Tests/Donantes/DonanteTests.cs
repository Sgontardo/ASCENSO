using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Donantes.Events;

namespace Ascenso.Programas.Domain.Tests.Donantes;

/// <summary>
/// HU-29 tarea 2.3: agregado <see cref="Donante"/> (registro, FA-5 desactivación, FA-6 contacto).
/// </summary>
public class DonanteTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    private static ContactoDelDonante Contacto(string correo = "ana@empresa.com")
        => ContactoDelDonante.Crear("Ana Pérez", correo, "0212-5551234").Valor;

    private static Donante Empresa()
    {
        var donante = Donante.Registrar(
            NombreODenominacion.Crear("Empresas Polar").Valor,
            TipoDeDonante.Empresa,
            IdentificacionFiscal.Crear(TipoDeDonante.Empresa, "J-12345678-9").Valor,
            Contacto(), Ahora).Valor;
        return donante;
    }

    [Fact]
    public void Registrar_NaceActivoYRegistraDonanteRegistrado()
    {
        var donante = Empresa();

        donante.Id.Should().NotBeEmpty();
        donante.Estado.Should().Be(EstadoDonante.Activo);
        donante.PuedeAportar.Should().BeTrue();
        donante.Tipo.Should().Be(TipoDeDonante.Empresa);
        var evento = donante.EventosDominio.Should().ContainSingle().Which.Should().BeOfType<DonanteRegistrado>().Subject;
        evento.DonanteId.Should().Be(donante.Id);
        evento.Tipo.Should().Be(TipoDeDonante.Empresa);
        evento.OcurridoEn.Should().Be(Ahora);
    }

    [Fact]
    public void Registrar_IdentificacionDeOtroTipo_EsFallo()
    {
        // Una cédula de persona no sirve para registrar una empresa.
        var cedula = IdentificacionFiscal.Crear(TipoDeDonante.Persona, "V-12345678").Valor;

        var r = Donante.Registrar(NombreODenominacion.Crear("Empresa X").Valor, TipoDeDonante.Empresa, cedula, Contacto(), Ahora);

        r.Error.Should().Be(DonanteErrors.IdentificacionInvalida);
    }

    // ── FA-6: contacto ────────────────────────────────────────────────────────

    [Fact]
    public void ActualizarContacto_FA6_CambiaYRegistraDonanteActualizado()
    {
        var donante = Empresa();
        donante.LimpiarEventos();
        var nuevo = Contacto("compras@empresa.com");

        var r = donante.ActualizarContacto(nuevo, Ahora.AddDays(1));

        r.EsExito.Should().BeTrue();
        donante.Contacto.Should().Be(nuevo);
        var evento = donante.EventosDominio.Should().ContainSingle().Which.Should().BeOfType<DonanteActualizado>().Subject;
        evento.ContactoAnterior.Correo.Should().Be("ana@empresa.com");
        evento.ContactoNuevo.Correo.Should().Be("compras@empresa.com");
    }

    [Fact]
    public void ActualizarContacto_SinCambios_NoRegistraEvento()
    {
        var donante = Empresa();
        donante.LimpiarEventos();

        donante.ActualizarContacto(Contacto(), Ahora).EsExito.Should().BeTrue();

        donante.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void Identificacion_FA6_NoTieneSetterPublico()
    {
        typeof(Donante).GetProperty(nameof(Donante.Identificacion))!.SetMethod.Should().BeNull();
        typeof(Donante).GetMethods().Should().NotContain(m => m.Name.Contains("Identificacion") && m.Name.StartsWith("Cambiar"));
    }

    [Fact]
    public void ActualizarContacto_SinContacto_LanzaExcepcion()
    {
        var accion = () => Empresa().ActualizarContacto(null!, Ahora);

        accion.Should().Throw<ArgumentNullException>();
    }

    // ── FA-5: desactivar ──────────────────────────────────────────────────────

    [Fact]
    public void Desactivar_FA5_PasaAInactivoYNoPuedeAportar()
    {
        var donante = Empresa();
        donante.LimpiarEventos();

        donante.Desactivar(Ahora).EsExito.Should().BeTrue();

        donante.Estado.Should().Be(EstadoDonante.Inactivo);
        donante.PuedeAportar.Should().BeFalse();
        donante.EventosDominio.Should().ContainSingle().Which.Should().BeOfType<DonanteDesactivado>()
            .Which.DonanteId.Should().Be(donante.Id);
    }

    [Fact]
    public void Desactivar_YaInactivo_NoTieneEfecto()
    {
        var donante = Empresa();
        donante.Desactivar(Ahora);
        donante.LimpiarEventos();

        donante.Desactivar(Ahora).EsExito.Should().BeTrue();

        donante.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void Inactivo_PuedeActualizarSuContacto()
    {
        var donante = Empresa();
        donante.Desactivar(Ahora);

        donante.ActualizarContacto(Contacto("nuevo@empresa.com"), Ahora).EsExito.Should().BeTrue();
    }
}

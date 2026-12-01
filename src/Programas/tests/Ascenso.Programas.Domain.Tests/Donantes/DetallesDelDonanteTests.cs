using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Donantes.Events;

namespace Ascenso.Programas.Domain.Tests.Donantes;

/// <summary>
/// HU-29 tarea 6.2: enmascarado y comparación de la identificación, error de duplicado (CA-29.1, FA-1)
/// y campos modificados del contacto (FA-6).
/// </summary>
public class DetallesDelDonanteTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(TipoDeDonante.Empresa, "J-12345678-9", "J-*****678-9")]
    [InlineData(TipoDeDonante.Persona, "V-12345678", "V-*****678")]
    [InlineData(TipoDeDonante.Egresado, "E-123456", "E-***456")]
    [InlineData(TipoDeDonante.Persona, "P-12345678-9", "P-*****678-9")]
    public void Enmascarada_OcultaLosPrimerosDigitos(TipoDeDonante tipo, string texto, string esperada)
    {
        IdentificacionFiscal.Crear(tipo, texto).Valor.Enmascarada.Should().Be(esperada);
    }

    [Fact]
    public void Crear_TipoDesconocido_IdentificacionInvalida()
    {
        IdentificacionFiscal.Crear((TipoDeDonante)99, "J-12345678-9").Error.Should().Be(DonanteErrors.IdentificacionInvalida);
    }

    [Fact]
    public void Igualdad_PorFormaNormalizada_YNuncaConNulosNiOtrosTipos()
    {
        var a = IdentificacionFiscal.Crear(TipoDeDonante.Empresa, "J-12345678-9").Valor;
        var b = IdentificacionFiscal.Crear(TipoDeDonante.Empresa, "j123456789").Valor;

        a.Equals((object)b).Should().BeTrue();
        a.GetHashCode().Should().Be(b.GetHashCode());
        a.ToString().Should().Be("J-12345678-9");
        IdentificacionFiscal? ninguna = null;
        object otroTipo = "J-12345678-9";
        a.Equals(ninguna).Should().BeFalse();
        a.Equals(otroTipo).Should().BeFalse();
    }

    [Fact]
    public void CA291_IdentificacionDuplicada_ConElIdExistente_LoLlevaEnDetalles()
    {
        var existente = Guid.NewGuid();

        var error = DonanteErrors.IdentificacionDuplicada(existente);

        error.Codigo.Should().Be(DonanteErrors.CodigoIdentificacionDuplicada);
        error.Detalles.Should().ContainSingle(d => d.Codigo == "donanteExistenteId" && d.Elemento == existente.ToString());
        DonanteErrors.IdentificacionDuplicada(null).Detalles.Should().BeNull();
    }

    [Theory]
    [InlineData("Luis Gómez", "ana@empresa.com", "0212-5551234", "Persona")]
    [InlineData("Ana Pérez", "compras@empresa.com", "0212-5551234", "Correo")]
    [InlineData("Ana Pérez", "ana@empresa.com", "0414-5559876", "Telefono")]
    public void FA6_DonanteActualizado_SoloLosCamposQueCambiaron(string persona, string correo, string telefono, string campo)
    {
        var anterior = ContactoDelDonante.Crear("Ana Pérez", "ana@empresa.com", "0212-5551234").Valor;
        var nuevo = ContactoDelDonante.Crear(persona, correo, telefono).Valor;

        new DonanteActualizado(Guid.NewGuid(), anterior, nuevo, Ahora).CamposModificados.Should().Equal(campo);
    }
}

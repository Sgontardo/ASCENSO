using Ascenso.Programas.Domain.Donantes;

namespace Ascenso.Programas.Domain.Tests.Donantes;

/// <summary>
/// HU-29 tarea 2.1: Value Objects del donante (formato por tipo, normalización, contacto).
/// </summary>
public class ValueObjectsDelDonanteTests
{
    // ── IdentificacionFiscal (Strategy por tipo de donante) ───────────────────

    [Theory]
    [InlineData("J-12345678-9", "J-12345678-9", "J123456789")]
    [InlineData("j123456789", "J-12345678-9", "J123456789")]
    [InlineData(" G-20000001-0 ", "G-20000001-0", "G200000010")]
    [InlineData("C 30000001 5", "C-30000001-5", "C300000015")]
    public void Empresa_RifValido_SeNormaliza(string texto, string valor, string normalizada)
    {
        var id = IdentificacionFiscal.Crear(TipoDeDonante.Empresa, texto).Valor;

        id.Valor.Should().Be(valor);
        id.Normalizada.Should().Be(normalizada);
        id.Tipo.Should().Be(TipoDeDonante.Empresa);
    }

    [Theory]
    [InlineData("V-12345678")]       // cédula: una empresa necesita RIF
    [InlineData("J-1234567-8")]      // faltan dígitos
    [InlineData("X-12345678-9")]     // letra no válida
    [InlineData("ABC-123")]
    [InlineData("")]
    [InlineData(null)]
    public void Empresa_FormatoInvalido_EsFallo(string? texto)
    {
        IdentificacionFiscal.Crear(TipoDeDonante.Empresa, texto).Error.Should().Be(DonanteErrors.IdentificacionInvalida);
    }

    [Theory]
    [InlineData(TipoDeDonante.Persona, "V-12345678", "V-12345678", "V12345678")]
    [InlineData(TipoDeDonante.Egresado, "e1234567", "E-1234567", "E1234567")]
    [InlineData(TipoDeDonante.Persona, "V-12345678-9", "V-12345678-9", "V123456789")]  // RIF personal
    [InlineData(TipoDeDonante.Egresado, "P-98765432-1", "P-98765432-1", "P987654321")]
    public void PersonaOEgresado_CedulaORifPersonal_SeNormaliza(TipoDeDonante tipo, string texto, string valor, string normalizada)
    {
        var id = IdentificacionFiscal.Crear(tipo, texto).Valor;

        id.Valor.Should().Be(valor);
        id.Normalizada.Should().Be(normalizada);
    }

    [Theory]
    [InlineData("J-12345678-9")]     // RIF de empresa
    [InlineData("V-12345")]          // cédula muy corta
    [InlineData("P-12345678")]       // P solo como RIF de 9 dígitos
    public void Persona_FormatoInvalido_EsFallo(string texto)
    {
        IdentificacionFiscal.Crear(TipoDeDonante.Persona, texto).Error.Should().Be(DonanteErrors.IdentificacionInvalida);
    }

    [Fact]
    public void CA291_MismaIdentificacionEscritaDistinto_SonIguales()
    {
        IdentificacionFiscal.Crear(TipoDeDonante.Empresa, "J-12345678-9").Valor
            .Should().Be(IdentificacionFiscal.Crear(TipoDeDonante.Empresa, "j123456789").Valor);
    }

    [Fact]
    public void Identificacion_Enmascarada_SoloMuestraLosUltimosDigitos()
    {
        IdentificacionFiscal.Crear(TipoDeDonante.Empresa, "J-12345678-9").Valor.Enmascarada.Should().Be("J-*****678-9");
    }

    // ── NombreODenominacion ───────────────────────────────────────────────────

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" A ")]
    public void Nombre_VacioOCorto_EsFallo(string? texto)
    {
        NombreODenominacion.Crear(texto).Error.Should().Be(DonanteErrors.NombreInvalido);
    }

    [Fact]
    public void Nombre_DeMasDe150Caracteres_EsFallo()
    {
        NombreODenominacion.Crear(new string('a', 151)).Error.Should().Be(DonanteErrors.NombreInvalido);
    }

    [Fact]
    public void Nombre_SeRecorta()
    {
        NombreODenominacion.Crear("  Fundación Empresas Polar  ").Valor.Valor.Should().Be("Fundación Empresas Polar");
    }

    // ── ContactoDelDonante ────────────────────────────────────────────────────

    private static Ascenso.Programas.Domain.Shared.Result<ContactoDelDonante> Contacto(string? persona = "Ana Pérez",
        string? correo = "ana.perez@empresa.com", string? telefono = "+58 212-555-1234")
        => ContactoDelDonante.Crear(persona, correo, telefono);

    [Fact]
    public void Contacto_Valido_NormalizaElCorreo()
    {
        var c = Contacto(correo: "  Ana.Perez@Empresa.COM ").Valor;

        c.Persona.Should().Be("Ana Pérez");
        c.Correo.Should().Be("ana.perez@empresa.com");
        c.Telefono.Should().Be("+58 212-555-1234");
    }

    [Theory]
    [InlineData(null)]
    [InlineData("A")]
    public void Contacto_PersonaInvalida_EsFallo(string? persona)
    {
        Contacto(persona: persona).Error.Should().Be(DonanteErrors.ContactoPersonaInvalida);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("sin-arroba")]
    [InlineData("a@b")]
    [InlineData("dos@@correo.com")]
    public void Contacto_CorreoInvalido_EsFallo(string? correo)
    {
        Contacto(correo: correo).Error.Should().Be(DonanteErrors.CorreoInvalido);
    }

    [Fact]
    public void Contacto_CorreoDeMasDe254Caracteres_EsFallo()
    {
        Contacto(correo: new string('a', 250) + "@x.com").Error.Should().Be(DonanteErrors.CorreoInvalido);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("123")]
    [InlineData("telefono")]
    [InlineData("+58 212 555 1234 5678 99")]
    public void Contacto_TelefonoInvalido_EsFallo(string? telefono)
    {
        Contacto(telefono: telefono).Error.Should().Be(DonanteErrors.TelefonoInvalido);
    }

    [Fact]
    public void Contacto_IgualdadPorValor()
    {
        Contacto().Valor.Should().Be(Contacto(correo: "ANA.PEREZ@empresa.com").Valor);
    }
}

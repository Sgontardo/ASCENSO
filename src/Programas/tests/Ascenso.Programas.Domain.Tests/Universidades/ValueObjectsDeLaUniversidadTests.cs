using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Domain.Tests.Universidades;

/// <summary>HU-30 tarea 2.1: value objects de la universidad aliada y su convenio (design decisión 2).</summary>
public class ValueObjectsDeLaUniversidadTests
{
    [Theory]
    [InlineData("J-00012345-0", "J000123450", "J-00012345-0")]
    [InlineData("g200012345", "G200012345", "G-20001234-5")]
    public void IdentificacionLegal_RifDeEmpresaOPublico_SeNormaliza(string texto, string normalizada, string valor)
    {
        var id = IdentificacionLegal.Crear(texto).Valor;

        id.Normalizada.Should().Be(normalizada);
        id.Valor.Should().Be(valor);
    }

    [Theory]
    [InlineData("V-12345678")]
    [InlineData("C-00012345-0")]
    [InlineData("J-123")]
    [InlineData("")]
    [InlineData(null)]
    public void IdentificacionLegal_Invalida(string? texto)
    {
        IdentificacionLegal.Crear(texto).Error.Should().Be(UniversidadErrors.IdentificacionInvalida);
    }

    [Fact]
    public void IdentificacionLegal_IgualdadPorFormaNormalizada()
    {
        IdentificacionLegal.Crear("J-00012345-0").Valor.Should().Be(IdentificacionLegal.Crear("j000123450").Valor);
    }

    [Theory]
    [InlineData("UC")]
    [InlineData("")]
    public void NombreDeUniversidad_DeTresA200(string nombre)
    {
        NombreDeUniversidad.Crear(nombre).Error.Should().Be(UniversidadErrors.NombreInvalido);
        NombreDeUniversidad.Crear("  Universidad Católica Andrés Bello  ").Valor.Valor.Should().Be("Universidad Católica Andrés Bello");
        NombreDeUniversidad.Crear(new string('a', 201)).EsFallo.Should().BeTrue();
    }

    [Fact]
    public void ContactoDesignado_Valido_YCorreoEnMinusculas()
    {
        var c = ContactoDesignado.Crear("María Gómez", "Coordinadora de becas", "Becas@UCAB.edu.ve", "0212-4074444").Valor;

        c.Correo.Should().Be("becas@ucab.edu.ve");
        c.Cargo.Should().Be("Coordinadora de becas");
    }

    [Theory]
    [InlineData("M", "Cargo", "a@b.com", "02124074444")]
    [InlineData("María", "C", "a@b.com", "02124074444")]
    [InlineData("María", "Cargo", "sin-arroba", "02124074444")]
    [InlineData("María", "Cargo", "a@b.com", "123")]
    public void ContactoDesignado_Invalido(string nombre, string cargo, string correo, string telefono)
    {
        ContactoDesignado.Crear(nombre, cargo, correo, telefono).Error.Should().Be(UniversidadErrors.ContactoInvalido);
    }

    [Fact]
    public void DatosBancarios_VeinteDigitos_YSeEnmascaran()
    {
        var d = DatosBancariosDeLaUniversidad.Crear("Banco Mercantil", TipoDeCuenta.Corriente, "0105-0123-45-0000001234", "UCAB").Valor;

        d.NumeroDeCuenta.Should().Be("01050123450000001234");
        d.CuentaEnmascarada.Should().Be("****1234");
    }

    [Theory]
    [InlineData("Banco", 1, "0105012345000000123")]
    [InlineData("Banco", 1, "0105012345000000123A")]
    [InlineData("B", 1, "01050123450000001234")]
    [InlineData("Banco", 9, "01050123450000001234")]
    public void DatosBancarios_Invalidos(string banco, int tipo, string cuenta)
    {
        DatosBancariosDeLaUniversidad.Crear(banco, (TipoDeCuenta)tipo, cuenta, "UCAB").Error
            .Should().Be(UniversidadErrors.DatosBancariosInvalidos);
    }

    [Fact]
    public void Vigencia_FinPosteriorAlInicio_YContiene()
    {
        var v = VigenciaDelConvenio.Crear(new DateOnly(2026, 1, 1), new DateOnly(2028, 12, 31)).Valor;

        v.Contiene(new DateOnly(2026, 1, 1)).Should().BeTrue();
        v.Contiene(new DateOnly(2028, 12, 31)).Should().BeTrue();
        v.Contiene(new DateOnly(2029, 1, 1)).Should().BeFalse();
        v.Contiene(new DateOnly(2025, 12, 31)).Should().BeFalse();
    }

    [Theory]
    [InlineData(2026, 1, 1, 2026, 1, 1)]
    [InlineData(2027, 1, 1, 2026, 1, 1)]
    public void FA2_Vigencia_FinNoPosteriorAlInicio(int ai, int mi, int di, int af, int mf, int df)
    {
        VigenciaDelConvenio.Crear(new DateOnly(ai, mi, di), new DateOnly(af, mf, df)).Error
            .Should().Be(ConvenioErrors.FechasInvalidas);
    }

    [Fact]
    public void IntegracionAcademica_Numerica_ConEscala()
    {
        var i = IntegracionAcademica.Crear("https://api.ucab.edu.ve/notas", FormatoDeNotas.Numerica, 0, 20).Valor;

        i.UrlDeLaApi.Should().Be("https://api.ucab.edu.ve/notas");
        i.EscalaMaxima.Should().Be(20);
    }

    [Theory]
    [InlineData("https://usuario:clave@api.ucab.edu.ve/notas")]
    [InlineData("https://api.ucab.edu.ve/notas?token=abc")]
    [InlineData("https://api.ucab.edu.ve/notas?apiKey=abc")]
    [InlineData("ftp://api.ucab.edu.ve")]
    [InlineData("no-es-url")]
    public void IntegracionAcademica_SinCredencialesNiOtrosEsquemas(string url)
    {
        IntegracionAcademica.Crear(url, FormatoDeNotas.Numerica, 0, 20).Error.Should().Be(UniversidadErrors.IntegracionInvalida);
    }

    [Fact]
    public void IntegracionAcademica_EscalaIncoherente_OAlfabeticaSinEscala()
    {
        IntegracionAcademica.Crear("https://api.u.edu/notas", FormatoDeNotas.Numerica, 20, 0).EsFallo.Should().BeTrue();
        IntegracionAcademica.Crear("https://api.u.edu/notas", FormatoDeNotas.Numerica, null, null).EsFallo.Should().BeTrue();
        IntegracionAcademica.Crear("https://api.u.edu/notas", FormatoDeNotas.Alfabetica, null, null).EsExito.Should().BeTrue();
    }

    [Fact]
    public void ReferenciaDeArchivo_SoloPdfHastaDiezMegas()
    {
        ReferenciaDeArchivo.Crear("convenios/u1/convenio.pdf", "application/pdf", 1024).EsExito.Should().BeTrue();
        ReferenciaDeArchivo.Crear("convenios/u1/convenio.png", "image/png", 1024).Error.Should().Be(ConvenioErrors.DocumentoInvalido);
        ReferenciaDeArchivo.Crear("convenios/u1/convenio.pdf", "application/pdf", 0).EsFallo.Should().BeTrue();
        ReferenciaDeArchivo.Crear("convenios/u1/convenio.pdf", "application/pdf", ReferenciaDeArchivo.TamanoMaximo + 1).EsFallo.Should().BeTrue();
        ReferenciaDeArchivo.Crear("", "application/pdf", 10).EsFallo.Should().BeTrue();
    }

    [Theory]
    [InlineData("Ingeniería Informática", true)]
    [InlineData("I", false)]
    public void NombreDeCarrera_DeDosA150(string nombre, bool valido)
    {
        NombreDeCarrera.Crear(nombre).EsExito.Should().Be(valido);
    }

    [Fact]
    public void ResumenDelConvenio_DeDiezADosMil()
    {
        ResumenDelConvenio.Crear("Convenio marco").EsExito.Should().BeTrue();
        ResumenDelConvenio.Crear("Corto").Error.Should().Be(ConvenioErrors.ResumenInvalido);
        ResumenDelConvenio.Crear(new string('a', 2001)).EsFallo.Should().BeTrue();
    }

    [Fact]
    public void FechaDeCaracas_UsaUtcMenosCuatro()
    {
        FechaDeCaracas.De(new DateTimeOffset(2027, 1, 1, 3, 59, 0, TimeSpan.Zero)).Should().Be(new DateOnly(2026, 12, 31));
        FechaDeCaracas.De(new DateTimeOffset(2027, 1, 1, 4, 0, 0, TimeSpan.Zero)).Should().Be(new DateOnly(2027, 1, 1));
    }
}

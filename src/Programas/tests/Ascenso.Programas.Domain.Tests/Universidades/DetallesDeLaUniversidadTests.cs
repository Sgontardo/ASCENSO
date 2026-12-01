using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Domain.Universidades.Events;

namespace Ascenso.Programas.Domain.Tests.Universidades;

/// <summary>HU-30 tarea 6.2: igualdad, representación y límites de los value objects y eventos de la universidad.</summary>
public class DetallesDeLaUniversidadTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 6, 15, 16, 0, 0, TimeSpan.Zero);

    [Fact]
    public void IdentificacionLegal_IgualdadYRepresentacion()
    {
        var a = IdentificacionLegal.Crear("J-00012345-0").Valor;
        IdentificacionLegal? ninguna = null;
        object otroTipo = "J-00012345-0";

        a.Equals(ninguna).Should().BeFalse();
        a.Equals(otroTipo).Should().BeFalse();
        a.Equals((object)IdentificacionLegal.Crear("j000123450").Valor).Should().BeTrue();
        a.GetHashCode().Should().Be(IdentificacionLegal.Crear("J000123450").Valor.GetHashCode());
        a.ToString().Should().Be("J-00012345-0");
    }

    [Fact]
    public void Representaciones_SinDatosSensibles()
    {
        NombreDeUniversidad.Crear("Universidad Central").Valor.ToString().Should().Be("Universidad Central");
        NombreDeCarrera.Crear("Medicina").Valor.ToString().Should().Be("Medicina");
        DatosBancariosDeLaUniversidad.Crear("Banesco", TipoDeCuenta.Ahorro, "01340000000000009876", "UCV").Valor
            .ToString().Should().Be("Banesco ****9876");
    }

    [Theory]
    [InlineData("María", "Cargo", "a@b.com", "02124074444", true)]
    [InlineData("María", "Cargo", "a@b.com", "0212 abc", false)]
    [InlineData("María", "Cargo", "a@b.com", "1234567890123456", false)]
    [InlineData(null, null, null, null, false)]
    public void ContactoDesignado_Limites(string? nombre, string? cargo, string? correo, string? telefono, bool valido)
    {
        ContactoDesignado.Crear(nombre, cargo, correo, telefono).EsExito.Should().Be(valido);
    }

    [Fact]
    public void ContactoDesignado_CamposDemasiadoLargos()
    {
        ContactoDesignado.Crear(new string('a', 151), "Cargo", "a@b.com", "02124074444").EsFallo.Should().BeTrue();
        ContactoDesignado.Crear("María", new string('a', 101), "a@b.com", "02124074444").EsFallo.Should().BeTrue();
        ContactoDesignado.Crear("María", "Cargo", new string('a', 250) + "@b.com", "02124074444").EsFallo.Should().BeTrue();
    }

    [Fact]
    public void DatosBancarios_TitularYNulos()
    {
        DatosBancariosDeLaUniversidad.Crear("Banco", TipoDeCuenta.Corriente, "01050123450000001234", "U").EsFallo.Should().BeTrue();
        DatosBancariosDeLaUniversidad.Crear(null, TipoDeCuenta.Corriente, null, null).EsFallo.Should().BeTrue();
    }

    [Fact]
    public void IntegracionAcademica_UrlLargaOFormatoDesconocido()
    {
        IntegracionAcademica.Crear("https://api.u.edu/" + new string('a', 500), FormatoDeNotas.Alfabetica, null, null).EsFallo.Should().BeTrue();
        IntegracionAcademica.Crear("https://api.u.edu/notas", (FormatoDeNotas)9, null, null).EsFallo.Should().BeTrue();
        IntegracionAcademica.Crear(null, FormatoDeNotas.Alfabetica, null, null).EsFallo.Should().BeTrue();
        IntegracionAcademica.Crear("https://api.u.edu/notas?periodo=2026", FormatoDeNotas.Alfabetica, 1, 2).Valor
            .EscalaMinima.Should().BeNull("la escala solo aplica a notas numéricas");
    }

    [Fact]
    public void ReferenciaDeArchivo_RutaLargaONula()
    {
        ReferenciaDeArchivo.Crear(new string('a', 501), "application/pdf", 10).EsFallo.Should().BeTrue();
        ReferenciaDeArchivo.Crear(null, "application/pdf", 10).EsFallo.Should().BeTrue();
    }

    [Fact]
    public void Nombres_Nulos()
    {
        NombreDeUniversidad.Crear(null).EsFallo.Should().BeTrue();
        NombreDeCarrera.Crear(null).EsFallo.Should().BeTrue();
        NombreDeCarrera.Crear(new string('a', 151)).EsFallo.Should().BeTrue();
        ResumenDelConvenio.Crear(null).EsFallo.Should().BeTrue();
    }

    [Fact]
    public void ComprobanteOtp_GuardaPropositoYHuella()
    {
        var c = ComprobanteOtp.Crear("Proposito", "huella", Ahora);

        c.Should().Be(new ComprobanteOtp("Proposito", "huella", Ahora));
    }

    [Fact]
    public void Eventos_SonValoresComparables()
    {
        var id = Guid.NewGuid();
        var convenio = Guid.NewGuid();
        var inicio = new DateOnly(2026, 1, 1);
        var fin = new DateOnly(2028, 12, 31);
        IReadOnlyList<CarreraRegistrada> carreras = [new(Guid.Empty, "Derecho")];
        IReadOnlyList<Guid> programas = [];

        new UniversidadAliadaRegistrada(id, "U", convenio, inicio, fin, carreras, Ahora)
            .Should().Be(new UniversidadAliadaRegistrada(id, "U", convenio, inicio, fin, carreras, Ahora));
        new ConvenioRenovado(id, convenio, null, inicio, fin, Ahora).Should().Be(new ConvenioRenovado(id, convenio, null, inicio, fin, Ahora));
        new ConvenioVencido(id, convenio, fin, programas, Ahora).Should().Be(new ConvenioVencido(id, convenio, fin, programas, Ahora));
        new CarreraDelConvenioAgregada(id, convenio, "Derecho", Ahora).ToString().Should().Contain("Derecho");
        new CarreraDelConvenioRetirada(id, convenio, "Derecho", Ahora).ToString().Should().Contain("Derecho");
        new DatosBancariosDeLaUniversidadCambiados(id, "Banesco", "****9876", Ahora).ToString().Should().Contain("****9876");
        new CarreraRegistrada(convenio, "Derecho").Should().Be(new CarreraRegistrada(convenio, "Derecho"));
    }
}

using static Ascenso.Programas.Domain.Tests.Programas.Configuraciones.ConfiguracionDePrueba;

namespace Ascenso.Programas.Domain.Tests.Programas.Configuraciones;

/// <summary>
/// Tarea 2.3 (HU-27): <see cref="ConfiguracionDelPrograma.Crear"/> valida formato, nunca completitud.
/// </summary>
public class ConfiguracionDelProgramaTests
{
    [Fact]
    public void Crear_FA1_ConfiguracionVacia_EsValida()
    {
        var r = ConfiguracionDelPrograma.Crear(BorradorVacio(), exigeCompromiso: true);

        r.EsExito.Should().BeTrue();
        r.Valor.Universidades.Should().BeEmpty();
        r.Valor.Condiciones.Should().BeEmpty();
        r.Valor.Renovacion.Should().BeNull();
        r.Valor.Plazos.Should().BeNull();
    }

    [Fact]
    public void Crear_UniversidadRepetida_EsFallo()
    {
        var borrador = BorradorCompleto(universidades: [Universidad(UniversidadA), Universidad(UniversidadA, CarreraDerecho)]);

        var r = ConfiguracionDelPrograma.Crear(borrador, exigeCompromiso: true);

        r.Error.Should().Be(ConfiguracionErrors.UniversidadRepetida);
    }

    [Fact]
    public void Crear_CondicionConNombreRepetido_SinDistinguirMayusculas_EsFallo()
    {
        var otra = CondicionDePermanencia.Crear("PROMEDIO MÍNIMO", TipoDeDato.Numero, 12m, null, true, Consecuencia.LlamadoDeAtencion, false).Valor;
        var borrador = BorradorCompleto(condiciones: [PromedioMinimo(), otra]);

        var r = ConfiguracionDelPrograma.Crear(borrador, exigeCompromiso: true);

        r.Error.Should().Be(ConfiguracionErrors.CondicionRepetida);
    }

    [Fact]
    public void Crear_CA275_SinCompromisoExigido_DescartaDiasYTextoDelCompromiso()
    {
        var r = ConfiguracionDelPrograma.Crear(BorradorCompleto(), exigeCompromiso: false);

        r.Valor.TextoDelCompromiso.Should().BeNull();
        r.Valor.Plazos!.DiasParaEntregarCompromiso.Should().BeNull();
    }

    [Fact]
    public void Crear_ConCompromisoExigido_ConservaDiasYTexto()
    {
        var r = ConfiguracionDelPrograma.Crear(BorradorCompleto(), exigeCompromiso: true);

        r.Valor.TextoDelCompromiso.Should().Be(TextoCompromiso);
        r.Valor.Plazos!.DiasParaEntregarCompromiso.Should().Be(15);
    }

    [Fact]
    public void Crear_TextoDelCompromisoDeMasDe10000Caracteres_EsFallo()
    {
        var r = ConfiguracionDelPrograma.Crear(BorradorCompleto(texto: new string('a', 10_001)), exigeCompromiso: true);

        r.Error.Should().Be(ConfiguracionErrors.TextoDelCompromisoDemasiadoLargo);
    }

    [Fact]
    public void Crear_TextoDelCompromisoSoloEspacios_SeGuardaComoVacio()
    {
        var r = ConfiguracionDelPrograma.Crear(BorradorCompleto(texto: "   "), exigeCompromiso: true);

        r.Valor.TextoDelCompromiso.Should().BeNull();
    }

    [Fact]
    public void ApartadosDistintosDe_SinConfiguracionPrevia_DevuelveTodosLosApartadosConDatos()
    {
        var nueva = Configuracion();

        nueva.ApartadosDistintosDe(null).Should().BeEquivalentTo(
            ["Universidades", "Condiciones", "Renovacion", "Plazos", "TextoDelCompromiso"]);
    }

    [Fact]
    public void ApartadosDistintosDe_SoloCambianLosPlazos()
    {
        var anterior = Configuracion();
        var nueva = Configuracion(BorradorCompleto(plazos: Plazos(respuesta: 20)));

        nueva.ApartadosDistintosDe(anterior).Should().Equal("Plazos");
    }

    [Fact]
    public void ApartadosDistintosDe_ConfiguracionIgual_NoDevuelveNada()
    {
        Configuracion().ApartadosDistintosDe(Configuracion()).Should().BeEmpty();
    }
}

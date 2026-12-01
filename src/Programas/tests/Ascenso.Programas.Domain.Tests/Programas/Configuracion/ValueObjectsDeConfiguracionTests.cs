using static Ascenso.Programas.Domain.Tests.Programas.Configuraciones.ConfiguracionDePrueba;

namespace Ascenso.Programas.Domain.Tests.Programas.Configuraciones;

/// <summary>
/// Tarea 2.1 (HU-27): Value Objects de la configuración. Validan solo el formato;
/// la completitud se exige al enviar (VerificadorDeCompletitudTests).
/// </summary>
public class ValueObjectsDeConfiguracionTests
{
    // ── CondicionDePermanencia ────────────────────────────────────────────────

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("ab")]
    public void Condicion_NombreMuyCorto_EsFallo(string nombre)
    {
        var r = CondicionDePermanencia.Crear(nombre, TipoDeDato.SiNo, null, null, true, Consecuencia.Suspension, false);

        r.EsFallo.Should().BeTrue();
        r.Error.Should().Be(ConfiguracionErrors.NombreDeCondicionInvalido);
    }

    [Fact]
    public void Condicion_NombreDeMasDe100Caracteres_EsFallo()
    {
        var r = CondicionDePermanencia.Crear(new string('x', 101), TipoDeDato.Texto, null, null, true, null, false);

        r.Error.Should().Be(ConfiguracionErrors.NombreDeCondicionInvalido);
    }

    [Fact]
    public void Condicion_NombreSeRecorta()
    {
        var r = CondicionDePermanencia.Crear("  Horas de servicio  ", TipoDeDato.Numero, 10m, null, true, null, false);

        r.Valor.Nombre.Should().Be("Horas de servicio");
    }

    [Fact]
    public void Condicion_LimitesEnTipoNoNumerico_EsFallo()
    {
        var r = CondicionDePermanencia.Crear("Reporte firmado", TipoDeDato.Archivo, 1m, null, true, Consecuencia.Suspension, false);

        r.Error.Should().Be(ConfiguracionErrors.LimitesSoloParaNumeros);
    }

    [Fact]
    public void Condicion_LimitesInconsistentes_MinimoMayorQueMaximo_EsFallo()
    {
        // Escenario "Límites inconsistentes": mínimo 18 y máximo 15
        var r = CondicionDePermanencia.Crear("Créditos aprobados", TipoDeDato.Numero, 18m, 15m, true, Consecuencia.Suspension, false);

        r.Error.Should().Be(ConfiguracionErrors.LimitesInconsistentes);
    }

    [Fact]
    public void Condicion_FA1_SinConsecuenciaNiLimites_SeAceptaAlGuardar()
    {
        // FA-1: el guardado parcial admite condiciones incompletas
        var r = CondicionDePermanencia.Crear("Horas de servicio", TipoDeDato.Numero, null, null, true, null, false);

        r.EsExito.Should().BeTrue();
        r.Valor.TieneConsecuencia.Should().BeFalse();
        r.Valor.TieneLimite.Should().BeFalse();
    }

    [Fact]
    public void Condicion_BaseNoNumerica_EsFallo()
    {
        var r = CondicionDePermanencia.Crear("Promedio mínimo", TipoDeDato.Texto, null, null, true, Consecuencia.Suspension, true);

        r.Error.Should().Be(ConfiguracionErrors.CondicionBaseInvalida);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(20.5)]
    public void Condicion_BaseConMinimoFueraDeLaEscala0a20_EsFallo(decimal minimo)
    {
        var r = CondicionDePermanencia.Crear("Promedio mínimo", TipoDeDato.Numero, minimo, null, true, Consecuencia.Suspension, true);

        r.Error.Should().Be(ConfiguracionErrors.CondicionBaseInvalida);
    }

    [Fact]
    public void Condicion_CA271_PromedioMinimo15ConSuspension_EsValida()
    {
        var c = PromedioMinimo();

        c.EsPromedioMinimo.Should().BeTrue();
        c.Minimo.Should().Be(15m);
        c.Consecuencia.Should().Be(Consecuencia.Suspension);
    }

    // ── UniversidadElegible ───────────────────────────────────────────────────

    [Fact]
    public void Universidad_SinId_EsFallo()
    {
        var r = UniversidadElegible.Crear(Guid.Empty, [CarreraIngenieria]);

        r.Error.Should().Be(ConfiguracionErrors.UniversidadInvalida);
    }

    [Fact]
    public void Universidad_CarreraRepetida_EsFallo()
    {
        var r = UniversidadElegible.Crear(UniversidadA, [CarreraIngenieria, CarreraIngenieria]);

        r.Error.Should().Be(ConfiguracionErrors.CarreraRepetida);
    }

    [Fact]
    public void Universidad_FA1_SinCarreras_SeAceptaAlGuardar()
    {
        var r = UniversidadElegible.Crear(UniversidadA, Array.Empty<Guid>());

        r.EsExito.Should().BeTrue();
        r.Valor.CarreraIds.Should().BeEmpty();
    }

    [Fact]
    public void Universidad_IgualdadPorValor()
    {
        var a = UniversidadElegible.Crear(UniversidadA, [CarreraIngenieria, CarreraDerecho]).Valor;
        var b = UniversidadElegible.Crear(UniversidadA, [CarreraIngenieria, CarreraDerecho]).Valor;

        a.Should().Be(b);
    }

    // ── ReglasDeRenovacion ────────────────────────────────────────────────────

    [Theory]
    [InlineData(0)]
    [InlineData(-3)]
    [InlineData(20.01)]
    public void Renovacion_PromedioFueraDe0a20_EsFallo(decimal promedio)
    {
        var r = ReglasDeRenovacion.Crear(promedio, 30, false);

        r.Error.Should().Be(ConfiguracionErrors.RenovacionInvalida);
    }

    [Fact]
    public void Renovacion_VentanaNegativa_EsFallo()
    {
        var r = ReglasDeRenovacion.Crear(14m, -1, false);

        r.Error.Should().Be(ConfiguracionErrors.RenovacionInvalida);
    }

    [Fact]
    public void Renovacion_FA1_IncompletaSeAceptaAlGuardar()
    {
        var r = ReglasDeRenovacion.Crear(null, null, false);

        r.EsExito.Should().BeTrue();
        r.Valor.EstaCompleta.Should().BeFalse();
    }

    [Fact]
    public void Renovacion_CompletaConPromedioYVentana()
    {
        Renovacion().EstaCompleta.Should().BeTrue();
    }

    // ── PlazosDelPrograma ─────────────────────────────────────────────────────

    [Fact]
    public void Plazos_Negativo_EsFallo()
    {
        var r = PlazosDelPrograma.Crear(10, 15, -1, 20, 5);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be(ConfiguracionErrors.CodigoPlazoInvalido);
    }

    [Fact]
    public void Plazos_FA1_CerosYVaciosSeAceptanAlGuardar()
    {
        var r = PlazosDelPrograma.Crear(0, null, null, 0, null);

        r.EsExito.Should().BeTrue();
    }

    [Fact]
    public void Plazos_SinCompromiso_DescartaLosDiasDelCompromiso()
    {
        var plazos = Plazos(compromiso: 15).SinCompromiso();

        plazos.DiasParaEntregarCompromiso.Should().BeNull();
        plazos.DiasParaResponderOferta.Should().Be(10);
    }
}

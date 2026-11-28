using static Ascenso.Programas.Domain.Tests.Programas.Configuraciones.ConfiguracionDePrueba;

namespace Ascenso.Programas.Domain.Tests.Programas.Configuraciones;

/// <summary>
/// Tarea 2.5 (HU-27): una prueba por regla de completitud (configuracion-completitud.spec.md).
/// </summary>
public class VerificadorDeCompletitudTests
{
    private static readonly VerificadorDeCompletitud Verificador = VerificadorDeCompletitud.PorDefecto();

    private static ResultadoDeCompletitud Verificar(BorradorDeConfiguracion borrador, bool exigeCompromiso = true)
        => Verificador.Verificar(Configuracion(borrador, exigeCompromiso), exigeCompromiso);

    private static IEnumerable<string> Codigos(ResultadoDeCompletitud r) => r.Faltantes.Select(f => f.Codigo);

    [Fact]
    public void CA271_ConfiguracionCompleta_NoTieneFaltantes()
    {
        var r = Verificar(BorradorCompleto());

        r.EstaCompleta.Should().BeTrue();
        r.Faltantes.Should().BeEmpty();
    }

    [Fact]
    public void SinConfiguracion_FaltaTodo()
    {
        var r = Verificador.Verificar(null, exigeCompromiso: false);

        Codigos(r).Should().Contain([
            ConfiguracionErrors.CodigoSinUniversidades,
            ConfiguracionErrors.CodigoSinCondiciones,
            ConfiguracionErrors.CodigoCondicionBaseRequerida,
            ConfiguracionErrors.CodigoRenovacionIncompleta,
            ConfiguracionErrors.CodigoPlazoInvalido]);
    }

    [Fact]
    public void SinUniversidades_Falta()
    {
        var r = Verificar(BorradorCompleto(universidades: []));

        Codigos(r).Should().Equal(ConfiguracionErrors.CodigoSinUniversidades);
    }

    [Fact]
    public void FA2_UniversidadSinCarreras_SenalaLaUniversidad()
    {
        var r = Verificar(BorradorCompleto(universidades: [Universidad(UniversidadA), UniversidadSinCarreras(UniversidadB)]));

        r.Faltantes.Should().ContainSingle()
            .Which.Should().Be(new Faltante(ConfiguracionErrors.CodigoUniversidadSinCarreras, UniversidadB.ToString()));
    }

    [Fact]
    public void SinCondiciones_Falta()
    {
        var r = Verificar(BorradorCompleto(condiciones: []));

        Codigos(r).Should().Contain(ConfiguracionErrors.CodigoSinCondiciones);
    }

    [Fact]
    public void CondicionBaseObligatoria_SinPromedioMinimo_Falta()
    {
        var r = Verificar(BorradorCompleto(condiciones: [HorasDeServicio()]));

        Codigos(r).Should().Equal(ConfiguracionErrors.CodigoCondicionBaseRequerida);
    }

    [Fact]
    public void CondicionBase_DosCondicionesBase_Falta()
    {
        var otraBase = CondicionDePermanencia.Crear("Índice académico", TipoDeDato.Numero, 12m, null, true, Consecuencia.Suspension, true).Valor;

        var r = Verificar(BorradorCompleto(condiciones: [PromedioMinimo(), otraBase]));

        Codigos(r).Should().Equal(ConfiguracionErrors.CodigoCondicionBaseRequerida);
    }

    [Fact]
    public void CondicionBase_SinMinimo_Falta()
    {
        var baseSinMinimo = CondicionDePermanencia.Crear("Promedio mínimo", TipoDeDato.Numero, null, 20m, true, Consecuencia.Suspension, true).Valor;

        var r = Verificar(BorradorCompleto(condiciones: [baseSinMinimo]));

        Codigos(r).Should().Equal(ConfiguracionErrors.CodigoCondicionBaseRequerida);
    }

    [Fact]
    public void CA274_CondicionSinConsecuencia_SenalaLaCondicion()
    {
        var r = Verificar(BorradorCompleto(condiciones: [PromedioMinimo(), ReporteFirmado(consecuencia: null)]));

        r.Faltantes.Should().ContainSingle()
            .Which.Should().Be(new Faltante(ConfiguracionErrors.CodigoCondicionSinConsecuencia, "Reporte firmado"));
    }

    [Fact]
    public void FA3_CondicionNumericaSinLimite_SenalaLaCondicion()
    {
        var r = Verificar(BorradorCompleto(condiciones: [PromedioMinimo(), HorasDeServicio(minimo: null, maximo: null)]));

        r.Faltantes.Should().ContainSingle()
            .Which.Should().Be(new Faltante(ConfiguracionErrors.CodigoCondicionNumericaSinLimite, "Horas de servicio"));
    }

    [Fact]
    public void CondicionNumericaConSoloMaximo_EsValida()
    {
        var r = Verificar(BorradorCompleto(condiciones: [PromedioMinimo(), HorasDeServicio(minimo: null, maximo: 40m)]));

        r.EstaCompleta.Should().BeTrue();
    }

    [Theory]
    [InlineData(null, 30)]
    [InlineData(14.0, null)]
    [InlineData(14.0, 0)]
    public void FA4_RenovacionIncompleta_Falta(double? promedio, int? ventana)
    {
        var renovacion = ReglasDeRenovacion.Crear((decimal?)promedio, ventana, false).Valor;

        var r = Verificar(BorradorCompleto(renovacion: renovacion));

        Codigos(r).Should().Equal(ConfiguracionErrors.CodigoRenovacionIncompleta);
    }

    [Fact]
    public void FA4_PlazoEnCero_SenalaElPlazo()
    {
        var r = Verificar(BorradorCompleto(plazos: Plazos(pausa: 0)));

        r.Faltantes.Should().ContainSingle()
            .Which.Should().Be(new Faltante(ConfiguracionErrors.CodigoPlazoInvalido, nameof(PlazosDelPrograma.DuracionMaximaDePausaEnDias)));
    }

    [Fact]
    public void FA4_PlazoVacio_SenalaElPlazo()
    {
        var r = Verificar(BorradorCompleto(plazos: Plazos(recordatorios: null)));

        r.Faltantes.Should().ContainSingle()
            .Which.Elemento.Should().Be(nameof(PlazosDelPrograma.DiasDeAntelacionDeRecordatorios));
    }

    [Fact]
    public void SinPlazos_SenalaCadaPlazoAplicable()
    {
        var r = Verificar(BorradorCompleto() with { Plazos = null }, exigeCompromiso: false);

        r.Faltantes.Select(f => f.Elemento).Should().BeEquivalentTo([
            nameof(PlazosDelPrograma.DiasParaResponderOferta),
            nameof(PlazosDelPrograma.DuracionMaximaDePausaEnDias),
            nameof(PlazosDelPrograma.DiasParaReporteAcademico),
            nameof(PlazosDelPrograma.DiasDeAntelacionDeRecordatorios)]);
    }

    [Fact]
    public void CA275_SinCompromisoExigido_NoPideDiasNiTexto()
    {
        var borrador = BorradorCompleto(plazos: Plazos(compromiso: null), texto: null);

        var r = Verificar(borrador, exigeCompromiso: false);

        r.EstaCompleta.Should().BeTrue();
    }

    [Fact]
    public void CompromisoExigido_SinDiasDeEntrega_Falta()
    {
        var r = Verificar(BorradorCompleto(plazos: Plazos(compromiso: null)), exigeCompromiso: true);

        r.Faltantes.Should().ContainSingle()
            .Which.Should().Be(new Faltante(ConfiguracionErrors.CodigoCompromisoIncompleto, nameof(PlazosDelPrograma.DiasParaEntregarCompromiso)));
    }

    [Fact]
    public void CompromisoExigido_SinTexto_Falta()
    {
        var r = Verificar(BorradorCompleto(texto: null), exigeCompromiso: true);

        r.Faltantes.Should().ContainSingle()
            .Which.Should().Be(new Faltante(ConfiguracionErrors.CodigoCompromisoIncompleto, "TextoDelCompromiso"));
    }

    [Fact]
    public void TodosLosFaltantesJuntos_UniversidadSinCarreras_CondicionSinConsecuencia_PlazoEnCero()
    {
        // Escenario "Todos los faltantes juntos"
        var borrador = BorradorCompleto(
            universidades: [UniversidadSinCarreras(UniversidadA)],
            condiciones: [PromedioMinimo(), ReporteFirmado(consecuencia: null)],
            plazos: Plazos(respuesta: 0));

        var r = Verificar(borrador);

        Codigos(r).Should().BeEquivalentTo([
            ConfiguracionErrors.CodigoUniversidadSinCarreras,
            ConfiguracionErrors.CodigoCondicionSinConsecuencia,
            ConfiguracionErrors.CodigoPlazoInvalido]);
    }

    [Fact]
    public void ReglaNueva_SeAgregaSinModificarElVerificador()
    {
        // Abierto/cerrado: el verificador compone reglas intercambiables
        var verificador = new VerificadorDeCompletitud([new ReglaQueSiempreFalta()]);

        verificador.Verificar(Configuracion(), true).Faltantes
            .Should().ContainSingle().Which.Codigo.Should().Be("Prueba.Falta");
    }

    private sealed class ReglaQueSiempreFalta : IReglaDeCompletitud
    {
        public IEnumerable<Faltante> Evaluar(ConfiguracionDelPrograma configuracion, bool exigeCompromiso)
            => [new Faltante("Prueba.Falta", "x")];
    }
}

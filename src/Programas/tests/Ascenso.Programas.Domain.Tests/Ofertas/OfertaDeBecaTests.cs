using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Domain.Tests.Ofertas;

/// <summary>HU-34 tarea 2.1: emitir la oferta, no doble beneficio y monto (CA-34.1, CA-34.5, INV-OFE-01, INV-OFE-09).</summary>
public class OfertaDeBecaTests
{
    // 28-nov-2026 15:00 UTC = 11:00 en Caracas.
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);
    private static readonly Guid Periodo = Guid.NewGuid();

    private static DatosDeOferta Datos(OrigenDeOferta origen = OrigenDeOferta.Ranking) => new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Periodo, origen);

    private static ReferenciaDeArchivo Carta() => ReferenciaDeArchivo.Crear("cartas/p/o.pdf", "application/pdf", 3_000).Valor;

    private static Result<OfertaDeBeca> Emitir(decimal monto = 600m, int duracion = 4, int dias = 10, ReferenciaDeArchivo? carta = null,
        Guid? reserva = null, DatosDeOferta? datos = null)
        => OfertaDeBeca.Emitir(Guid.NewGuid(), datos ?? Datos(), TipoCobertura.Parcial, 1_200m, Dinero.Crear(monto).Valor, duracion,
            ["Promedio mínimo: 15"], exigeCompromiso: true, dias, carta ?? Carta(), reserva ?? Guid.NewGuid(), Ahora);

    // ── Emitir (pasos 5–8) ────────────────────────────────────────────────────

    [Fact]
    public void CA341_Emitir_QuedaEmitidaConLoPrometidoCopiado()
    {
        var datos = Datos(OrigenDeOferta.ListaDeEspera);
        var reserva = Guid.NewGuid();

        var r = Emitir(datos: datos, reserva: reserva);

        r.EsExito.Should().BeTrue();
        var o = r.Valor;
        o.Estado.Should().Be(EstadoOferta.Emitida);
        (o.PostulacionId, o.ProgramaId, o.PostulanteId, o.PeriodoAcademicoId, o.Origen).Should()
            .Be((datos.PostulacionId, datos.ProgramaId, datos.PostulanteId, Periodo, OrigenDeOferta.ListaDeEspera));
        (o.MontoPorPeriodo.Valor, o.DuracionEnPeriodos, o.TipoDeCobertura, o.CostoDeReferenciaAplicado).Should()
            .Be((600m, 4, TipoCobertura.Parcial, 1_200m));
        o.Condiciones.Should().Equal("Promedio mínimo: 15");
        o.ExigeCompromiso.Should().BeTrue();
        o.ReservaId.Should().Be(reserva);
        o.Carta.Ruta.Should().Be("cartas/p/o.pdf");
        o.EmitidaEn.Should().Be(Ahora);
        var e = o.EventosDominio.OfType<OfertaEmitida>().Single();
        (e.OfertaId, e.PostulacionId, e.MontoPorPeriodo, e.Carta).Should().Be((o.Id, datos.PostulacionId, 600m, "cartas/p/o.pdf"));
    }

    [Fact]
    public void INVOFE09_FechaLimite_FinDelDiaEnCaracas()
    {
        var o = Emitir(dias: 10).Valor;

        o.FechaLimiteDeRespuesta.Should().Be(new DateTimeOffset(2026, 12, 8, 23, 59, 59, TimeSpan.FromHours(-4)));
    }

    [Fact]
    public void FechaLimite_UsaElDiaDeCaracas_AunqueEnUtcYaSeaOtroDia()
    {
        var tarde = new DateTimeOffset(2026, 11, 29, 2, 0, 0, TimeSpan.Zero);                  // 28-nov 22:00 en Caracas

        var o = OfertaDeBeca.Emitir(Guid.NewGuid(), Datos(), TipoCobertura.Total, 1_000m, Dinero.Crear(1_000m).Valor, 2, [], false, 1,
            Carta(), Guid.NewGuid(), tarde).Valor;

        o.FechaLimiteDeRespuesta.Should().Be(new DateTimeOffset(2026, 11, 29, 23, 59, 59, TimeSpan.FromHours(-4)));
    }

    [Theory]
    [InlineData(0, 4, 10)]
    [InlineData(600, 0, 10)]
    [InlineData(600, 4, 0)]
    public void INVOFE01_DatosInvalidos_NoNace(decimal monto, int duracion, int dias)
        => Emitir(monto, duracion, dias).EsFallo.Should().BeTrue();

    [Fact]
    public void INVOFE01_SinCartaOSinReserva_NoNace()
    {
        OfertaDeBeca.Emitir(Guid.NewGuid(), Datos(), TipoCobertura.Total, 1m, Dinero.Crear(1m).Valor, 1, [], false, 1, null!, Guid.NewGuid(), Ahora)
            .Error.Should().Be(OfertaErrors.CartaRequerida);
        Emitir(reserva: Guid.Empty).Error.Should().Be(OfertaErrors.ReservaRequerida);
        Emitir(monto: 0).Error.Should().Be(OfertaErrors.MontoInvalido);
        Emitir(duracion: 0).Error.Should().Be(OfertaErrors.DuracionInvalida);
        Emitir(dias: 0).Error.Should().Be(OfertaErrors.PlazoDeRespuestaInvalido);
    }

    [Fact]
    public void Eventos_LlevanSusDatos()
    {
        var o = Emitir().Valor;
        var emitida = o.EventosDominio.OfType<OfertaEmitida>().Single();
        System.Text.Json.JsonSerializer.Serialize(emitida).Should().Contain("\"DuracionEnPeriodos\":4").And.Contain("\"Origen\":\"Ranking\"");
        (emitida.ProgramaId, emitida.CicloId, emitida.PostulanteId, emitida.UniversidadId, emitida.CarreraId, emitida.PeriodoAcademicoId)
            .Should().Be((o.ProgramaId, o.CicloId, o.PostulanteId, o.UniversidadId, o.CarreraId, o.PeriodoAcademicoId));
        (emitida.ExigeCompromiso, emitida.FechaLimiteDeRespuesta, emitida.OcurridoEn).Should().Be((true, o.FechaLimiteDeRespuesta, Ahora));

        var rechazo = new PostulacionRechazadaPorDobleBeneficio(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "B", Guid.NewGuid(), Ahora);
        System.Text.Json.JsonSerializer.Serialize(rechazo).Should().Contain("\"Regla\":\"B\"");
        var faltante = new CostoDeMatriculaFaltante(Guid.NewGuid(), Guid.NewGuid(), Periodo, Guid.NewGuid(), Guid.NewGuid(), "Emisión de oferta", Ahora);
        System.Text.Json.JsonSerializer.Serialize(faltante).Should().Contain(Periodo.ToString()).And.Contain("OperacionBloqueada");
        o.CicloId.Should().NotBeEmpty();
        (o.UniversidadId, o.CarreraId, o.Version).Should().NotBe((Guid.Empty, Guid.Empty, 0));
    }

    [Fact]
    public void IdVacio_GeneraUno_CondicionesNulas_QuedanVacias_MontoNulo_EsInvalido()
    {
        var o = OfertaDeBeca.Emitir(Guid.Empty, Datos(), TipoCobertura.Total, null, Dinero.Crear(1m).Valor, 1, null!, false, 1, Carta(), Guid.NewGuid(), Ahora).Valor;
        o.Id.Should().NotBeEmpty();
        o.Condiciones.Should().BeEmpty();

        OfertaDeBeca.Emitir(Guid.NewGuid(), Datos(), TipoCobertura.Total, null, null!, 1, [], false, 1, Carta(), Guid.NewGuid(), Ahora)
            .Error.Should().Be(OfertaErrors.MontoInvalido);
    }

    // ── No doble beneficio (reglas A y B) ─────────────────────────────────────

    [Fact]
    public void CA345_ReglaB_DosCoberturasCompletas_BloqueaAunConAcumulacion()
    {
        var causante = new BecaVigente(Guid.NewGuid(), Guid.NewGuid(), EsCompleta: true);

        var v = ServicioDeNoDobleBeneficio.Verificar([causante], destinoCompleto: true, permiteAcumulacion: true, Periodo);

        v.Impide.Should().BeTrue();
        v.Regla.Should().Be(ReglaDeDobleBeneficio.B);
        v.Causante.Should().Be(causante);
    }

    [Fact]
    public void ReglaA_MismoPeriodoSinAcumulacion_Bloquea()
    {
        var v = ServicioDeNoDobleBeneficio.Verificar([new BecaVigente(Guid.NewGuid(), Periodo, false)], false, false, Periodo);

        (v.Impide, v.Regla).Should().Be((true, ReglaDeDobleBeneficio.A));
    }

    [Fact]
    public void ConAcumulacion_OtroPeriodo_OSinBecas_Permite()
    {
        ServicioDeNoDobleBeneficio.Verificar([new BecaVigente(Guid.NewGuid(), Periodo, false)], true, true, Periodo).Impide.Should().BeFalse();
        ServicioDeNoDobleBeneficio.Verificar([new BecaVigente(Guid.NewGuid(), Guid.NewGuid(), false)], false, false, Periodo).Impide.Should().BeFalse();
        ServicioDeNoDobleBeneficio.Verificar([new BecaVigente(Guid.NewGuid(), Guid.NewGuid(), true)], false, false, Periodo).Impide.Should().BeFalse();
        var libre = ServicioDeNoDobleBeneficio.Verificar([], true, false, Periodo);
        (libre.Impide, libre.Regla, libre.Causante).Should().Be((false, (ReglaDeDobleBeneficio?)null, (BecaVigente?)null));
    }

    // ── Monto del primer periodo (paso 3) ─────────────────────────────────────

    [Fact]
    public void CA341_Calculadora_Parcial50De1200Es600()
        => CalculadoraDeMontoDeOferta.Calcular(Cobertura.Parcial(50).Valor, Dinero.Crear(1_200m).Valor).Valor.Valor.Should().Be(600m);

    [Fact]
    public void Calculadora_TotalYFijo()
    {
        CalculadoraDeMontoDeOferta.Calcular(Cobertura.Total(), Dinero.Crear(1_200m).Valor).Valor.Valor.Should().Be(1_200m);
        CalculadoraDeMontoDeOferta.Calcular(Cobertura.MontoFijo(Dinero.Crear(300m).Valor).Valor, null).Valor.Valor.Should().Be(300m);
    }

    [Fact]
    public void FA3_SinCosto_NoCalcula()
    {
        CalculadoraDeMontoDeOferta.Calcular(Cobertura.Total(), null).Error.Should().Be(CostoErrors.FaltanteParaElPeriodo);
        CalculadoraDeMontoDeOferta.Calcular(Cobertura.Parcial(50).Valor, null).Error.Should().Be(CostoErrors.FaltanteParaElPeriodo);
    }
}

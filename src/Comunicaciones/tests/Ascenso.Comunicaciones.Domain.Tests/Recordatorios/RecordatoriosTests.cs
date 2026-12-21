using System.Reflection;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Ascenso.Comunicaciones.Domain.Recordatorios;

namespace Ascenso.Comunicaciones.Domain.Tests.Recordatorios;

public class AntelacionesTests
{
    [Fact]
    public void Crear_OrdenaDeMayorAMenor() =>
        Antelaciones.Crear(new[] { 2, 7, 14 }).Valor.Dias.Should().Equal(14, 7, 2);

    [Theory]
    [InlineData(new int[0])]
    [InlineData(new[] { 1, 2, 3, 4, 5, 6 })]
    [InlineData(new[] { 0 })]
    [InlineData(new[] { 91 })]
    [InlineData(new[] { 3, 3 })]
    public void Crear_ListasInvalidas(int[] dias) =>
        Antelaciones.Crear(dias).Error.Codigo.Should().StartWith("Validacion.");
}

public class PlazoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Hoy = new(2026, 12, 1);
    private static readonly DateOnly Limite = new(2026, 12, 8);

    private static Plazo Abrir() => Plazo.Abrir(TipoDePlazo.RespuestaAOferta, TipoDeDestinatario.Postulante, Guid.NewGuid(),
        Guid.NewGuid(), Guid.NewGuid(), Ahora.AddDays(7), Ahora).Valor;

    [Fact]
    public void CA_63_1_SieteDiasAntes_TocaElRecordatorioDe7() =>
        Abrir().DebeRecordarse(Hoy, Limite, Antelaciones.PorDefecto).Should().Be(7);

    [Fact]
    public void UnDiaQueNoEsAntelacion_NoToca() =>
        Abrir().DebeRecordarse(Hoy.AddDays(1), Limite, Antelaciones.PorDefecto).Should().BeNull();

    [Fact]
    public void FA_4_UnaAntelacionYaRecordada_NoSeRepite()
    {
        var plazo = Abrir();
        plazo.RegistrarRecordatorio(7, Ahora);

        plazo.DebeRecordarse(Hoy, Limite, Antelaciones.PorDefecto).Should().BeNull();
        plazo.EventosPendientes.OfType<RecordatorioEnviado>().Should().ContainSingle(e => e.AntelacionEnDias == 7);
    }

    [Fact]
    public void FA_1_UnPlazoCumplidoOAnulado_NoSeRecuerda()
    {
        var cumplido = Abrir();
        cumplido.Cumplir(Ahora);
        var anulado = Abrir();
        anulado.Anular(Ahora);

        cumplido.DebeRecordarse(Hoy, Limite, Antelaciones.PorDefecto).Should().BeNull();
        anulado.DebeRecordarse(Hoy, Limite, Antelaciones.PorDefecto).Should().BeNull();
        cumplido.Estado.Should().Be(EstadoDePlazo.Cumplido);
    }

    [Fact]
    public void Reprogramar_ConOtraFecha_VuelveAContarLasAntelaciones()
    {
        var plazo = Abrir();
        plazo.RegistrarRecordatorio(7, Ahora);

        plazo.Reprogramar(Ahora.AddDays(9), Ahora);

        plazo.RecordatoriosEnviados.Should().BeEmpty();
        plazo.DebeRecordarse(Hoy.AddDays(2), Limite.AddDays(2), Antelaciones.PorDefecto).Should().Be(7);
    }

    [Fact]
    public void Abrir_SinResponsable_EsInvalido() =>
        Plazo.Abrir(TipoDePlazo.Compromiso, TipoDeDestinatario.Becario, Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), Ahora, Ahora)
            .Error.Should().Be(RecordatoriosErrors.ReferenciaRequerida);
}

public class PoliticaDeComunicacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Hoy = new(2026, 12, 1);

    [Fact]
    public void PorDefecto_7y2() =>
        PoliticaDeComunicacion.PorDefecto(Guid.NewGuid(), Ahora).AntelacionesPara(Hoy).Dias.Should().Equal(7, 2);

    [Fact]
    public void FA_2_ElCambioAplicaDesdeElDiaSiguiente()
    {
        var politica = PoliticaDeComunicacion.PorDefecto(Guid.NewGuid(), Ahora);

        politica.CambiarAntelaciones(new[] { 10, 3, 1 }, Hoy, Ahora).EsExito.Should().BeTrue();

        politica.AntelacionesPara(Hoy).Dias.Should().Equal(7, 2);
        politica.AntelacionesPara(Hoy.AddDays(1)).Dias.Should().Equal(10, 3, 1);
        politica.EventosPendientes.Should().ContainSingle(e => e is AntelacionesDelProgramaCambiadas);
    }

    [Fact]
    public void DosCambiosElMismoDia_HoySigueLaListaOriginal()
    {
        var politica = PoliticaDeComunicacion.PorDefecto(Guid.NewGuid(), Ahora);
        politica.CambiarAntelaciones(new[] { 10 }, Hoy, Ahora);
        politica.CambiarAntelaciones(new[] { 5 }, Hoy, Ahora);

        politica.AntelacionesPara(Hoy).Dias.Should().Equal(7, 2);
        politica.AntelacionesPara(Hoy.AddDays(1)).Dias.Should().Equal(5);
    }

    [Fact]
    public void CambioInvalido_NoCambiaNada()
    {
        var politica = PoliticaDeComunicacion.PorDefecto(Guid.NewGuid(), Ahora);

        politica.CambiarAntelaciones(new[] { 3, 3 }, Hoy, Ahora).Error.Should().Be(RecordatoriosErrors.AntelacionRepetida);
        politica.AntelacionesPara(Hoy.AddDays(1)).Dias.Should().Equal(7, 2);
    }
}

public class PlazoDelComiteTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Cierre = Ahora.AddDays(5);

    private static Plazo Abrir(DateTimeOffset? creado = null)
    {
        var plazo = Plazo.Abrir(TipoDePlazo.RevisionDelComite, TipoDeDestinatario.Interno, Guid.NewGuid(), Guid.NewGuid(),
            Guid.NewGuid(), Cierre, creado ?? Ahora).Valor;
        return plazo;
    }

    [Fact]
    public void CA_64_1_OchoAsignacionesSeguidas_UnSoloAvisoConCantidad8CuandoSeCierraElLote()
    {
        var plazo = Abrir();
        for (var i = 0; i < 8; i++)
            plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, avisar: true, Ahora.AddSeconds(i));

        plazo.AvisoPendiente(Ahora.AddSeconds(30), TimeSpan.FromMinutes(1)).Should().BeNull("el lote sigue abierto");
        plazo.AvisoPendiente(Ahora.AddMinutes(2), TimeSpan.FromMinutes(1)).Should().Be(8);

        plazo.RegistrarAviso(Ahora.AddMinutes(2));
        plazo.AvisoPendiente(Ahora.AddMinutes(5), TimeSpan.FromMinutes(1)).Should().BeNull();
        plazo.EventosPendientes.OfType<AsignacionesAvisadasAlComite>().Should().ContainSingle(e => e.Cantidad == 8);
    }

    [Fact]
    public void LaMismaEvaluacionDosVeces_CuentaUnaSola()
    {
        var plazo = Abrir();
        var evaluacion = Guid.NewGuid();
        plazo.AgregarEvaluacion(evaluacion, Cierre, true, Ahora);
        plazo.AgregarEvaluacion(evaluacion, Cierre, true, Ahora);

        plazo.Pendientes.Should().Be(1);
        plazo.AsignacionesSinAvisar.Should().Be(1);
    }

    [Fact]
    public void FA_1_AlEnviarTodas_ElPlazoQuedaCumplidoYNoSeRecuerda()
    {
        var plazo = Abrir();
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();
        plazo.AgregarEvaluacion(a, Cierre, true, Ahora);
        plazo.AgregarEvaluacion(b, Cierre, true, Ahora);

        plazo.QuitarEvaluacion(a, Ahora);
        plazo.Estado.Should().Be(EstadoDePlazo.Pendiente);
        plazo.QuitarEvaluacion(b, Ahora);

        plazo.Estado.Should().Be(EstadoDePlazo.Cumplido);
        plazo.DebeRecordarseAlComite(Cierre.AddHours(-24), AntelacionesDelComite.PorDefecto).Should().BeNull();
    }

    [Fact]
    public void CA_64_2_y_64_4_A72HorasRecordatorioNormalYA24Urgente()
    {
        var plazo = Abrir();
        for (var i = 0; i < 3; i++)
            plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, true, Ahora);

        plazo.DebeRecordarseAlComite(Cierre.AddHours(-73), AntelacionesDelComite.PorDefecto).Should().BeNull();
        var a72 = plazo.DebeRecordarseAlComite(Cierre.AddHours(-71.5), AntelacionesDelComite.PorDefecto);
        a72.Should().Be(new RecordatorioDelComite(72, false, 3));
        plazo.RegistrarRecordatorioAlComite(a72!, AntelacionesDelComite.PorDefecto, Cierre.AddHours(-71.5));
        plazo.DebeRecordarseAlComite(Cierre.AddHours(-70), AntelacionesDelComite.PorDefecto).Should().BeNull();

        plazo.DebeRecordarseAlComite(Cierre.AddHours(-23.9), AntelacionesDelComite.PorDefecto)
            .Should().Be(new RecordatorioDelComite(24, true, 3));
    }

    [Fact]
    public void SiElProcesoEstuvoDetenido_SoloSeRecuerdaLaMasCercanaAlCierre()
    {
        var plazo = Abrir();
        plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, true, Ahora);

        var recordatorio = plazo.DebeRecordarseAlComite(Cierre.AddHours(-10), AntelacionesDelComite.PorDefecto)!;
        recordatorio.Horas.Should().Be(24);
        plazo.RegistrarRecordatorioAlComite(recordatorio, AntelacionesDelComite.PorDefecto, Cierre.AddHours(-10));

        plazo.RecordatoriosEnviados.Should().BeEquivalentTo(new[] { 72, 24 });
    }

    [Fact]
    public void UnaAntelacionAnteriorALaAsignacion_NoAplica()
    {
        var plazo = Abrir(creado: Cierre.AddHours(-48));
        plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, true, Cierre.AddHours(-48));

        plazo.DebeRecordarseAlComite(Cierre.AddHours(-47), AntelacionesDelComite.PorDefecto).Should().BeNull();
        plazo.DebeRecordarseAlComite(Cierre.AddHours(-20), AntelacionesDelComite.PorDefecto)!.Horas.Should().Be(24);
    }

    [Fact]
    public void FA_4_HorasDelComitePorPrograma()
    {
        var politica = PoliticaDeComunicacion.PorDefecto(Guid.NewGuid(), Ahora);

        politica.CambiarAntelacionesDelComite(new[] { 12, 48 }, Ahora).EsExito.Should().BeTrue();

        politica.AntelacionesDelComite.Horas.Should().Equal(48, 12);
        politica.AntelacionesDelComite.DeUrgencia.Should().Be(12);
        politica.CambiarAntelacionesDelComite(new[] { 0 }, Ahora).Error.Should().Be(RecordatoriosErrors.HorasFueraDeRango);
    }

    [Fact]
    public void HU_64_MismoLoteId_AgrupaLasEvaluacionesEnUnUnicoAviso()
    {
        var plazo = Abrir();
        var lote = Guid.NewGuid();
        for (var i = 0; i < 8; i++)
            plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, avisar: true, Ahora.AddSeconds(i), lote);

        plazo.AsignacionesSinAvisar.Should().Be(8);
        plazo.LotesListosParaAvisar(Ahora.AddSeconds(30), TimeSpan.FromMinutes(1)).Should().BeEmpty();
        plazo.LotesListosParaAvisar(Ahora.AddMinutes(2), TimeSpan.FromMinutes(1))
            .Should().ContainSingle().Which.Should().Be(new AvisoDeLoteListo(lote, 8));

        plazo.RegistrarAvisoDeLote(lote, Ahora.AddMinutes(2));

        plazo.AsignacionesSinAvisar.Should().Be(0);
        plazo.AvisosEnviados.Should().Be(1);
        plazo.EventosPendientes.OfType<AsignacionesAvisadasAlComite>()
            .Should().ContainSingle(e => e.Cantidad == 8 && e.LoteId == lote);
    }

    [Fact]
    public void HU_64_DosLotesDistintos_NoSeMezclanNiReinicianSusTemporizadores()
    {
        var plazo = Abrir();
        var loteA = Guid.NewGuid();
        var loteB = Guid.NewGuid();
        plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, avisar: true, Ahora, loteA);
        plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, avisar: true, Ahora.AddSeconds(30), loteB);
        plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, avisar: true, Ahora.AddSeconds(50), loteA);

        plazo.AsignacionesSinAvisar.Should().Be(3);
        plazo.LotesListosParaAvisar(Ahora.AddSeconds(95), TimeSpan.FromMinutes(1))
            .Should().ContainSingle().Which.Should().Be(new AvisoDeLoteListo(loteB, 1));
        plazo.LotesListosParaAvisar(Ahora.AddSeconds(120), TimeSpan.FromMinutes(1))
            .Should().BeEquivalentTo(new[] { new AvisoDeLoteListo(loteA, 2), new AvisoDeLoteListo(loteB, 1) });

        plazo.RegistrarAvisoDeLote(loteA, Ahora.AddSeconds(120));
        plazo.RegistrarAvisoDeLote(loteB, Ahora.AddSeconds(120));

        plazo.AsignacionesSinAvisar.Should().Be(0);
        plazo.AvisosEnviados.Should().Be(2);
        plazo.EventosPendientes.OfType<AsignacionesAvisadasAlComite>()
            .Should().BeEquivalentTo(new[]
            {
                new { Cantidad = 2, LoteId = (Guid?)loteA },
                new { Cantidad = 1, LoteId = (Guid?)loteB }
            });
    }

    [Fact]
    public void HU_64_SinLoteId_MantieneElRespaldoPorVentanaDeUnMinuto()
    {
        var plazo = Abrir();
        plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, avisar: true, Ahora);
        plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, avisar: true, Ahora.AddSeconds(20));

        plazo.AsignacionesSinAvisar.Should().Be(2);
        plazo.AvisoPendiente(Ahora.AddSeconds(79), TimeSpan.FromMinutes(1)).Should().BeNull();
        plazo.LotesListosParaAvisar(Ahora.AddSeconds(80), TimeSpan.FromMinutes(1))
            .Should().ContainSingle().Which.Should().Be(new AvisoDeLoteListo(null, 2));
        plazo.AvisoPendiente(Ahora.AddSeconds(80), TimeSpan.FromMinutes(1)).Should().Be(2);

        plazo.RegistrarAviso(Ahora.AddSeconds(80));

        plazo.AsignacionesSinAvisar.Should().Be(0);
        plazo.EventosPendientes.OfType<AsignacionesAvisadasAlComite>()
            .Should().ContainSingle(e => e.Cantidad == 2 && e.LoteId == null);
    }

    [Fact]
    public void HU_64_QuitarEvaluacion_DescuentaDelLotePendienteYEliminaElLoteVacio()
    {
        var plazo = Abrir();
        var lote = Guid.NewGuid();
        var evaluacion1 = Guid.NewGuid();
        var evaluacion2 = Guid.NewGuid();
        var evaluacion3 = Guid.NewGuid();
        plazo.AgregarEvaluacion(evaluacion1, Cierre, avisar: true, Ahora, lote);
        plazo.AgregarEvaluacion(evaluacion2, Cierre, avisar: true, Ahora, lote);
        plazo.AgregarEvaluacion(evaluacion3, Cierre, avisar: true, Ahora, lote);

        plazo.QuitarEvaluacion(evaluacion1, Ahora.AddSeconds(10));

        plazo.AsignacionesSinAvisar.Should().Be(2);
        plazo.LotesListosParaAvisar(Ahora.AddMinutes(2), TimeSpan.FromMinutes(1))
            .Should().ContainSingle().Which.Should().Be(new AvisoDeLoteListo(lote, 2));

        plazo.QuitarEvaluacion(evaluacion2, Ahora.AddSeconds(20));
        plazo.QuitarEvaluacion(evaluacion3, Ahora.AddSeconds(30));

        plazo.Estado.Should().Be(EstadoDePlazo.Cumplido);
        plazo.AsignacionesSinAvisar.Should().Be(0);
        plazo.LotesListosParaAvisar(Ahora.AddMinutes(2), TimeSpan.FromMinutes(1)).Should().BeEmpty();
    }

    [Fact]
    public void HU_64_QuitarEvaluacion_DeUnLote_NoAlteraOtroLote()
    {
        var plazo = Abrir();
        var loteA = Guid.NewGuid();
        var loteB = Guid.NewGuid();
        var deA = Guid.NewGuid();
        plazo.AgregarEvaluacion(deA, Cierre, avisar: true, Ahora, loteA);
        plazo.AgregarEvaluacion(Guid.NewGuid(), Cierre, avisar: true, Ahora, loteB);

        plazo.QuitarEvaluacion(deA, Ahora.AddSeconds(5));

        plazo.AsignacionesSinAvisar.Should().Be(1);
        plazo.LotesListosParaAvisar(Ahora.AddMinutes(2), TimeSpan.FromMinutes(1))
            .Should().ContainSingle().Which.Should().Be(new AvisoDeLoteListo(loteB, 1));
    }

    [Fact]
    public void HU_64_FilaLegadaConAsignacionesSinAvisarSinLotes_UsaElRespaldoPorVentana()
    {
        var plazo = Abrir();
        Establecer(plazo, nameof(Plazo.AsignacionesSinAvisar), 3);
        Establecer(plazo, nameof(Plazo.UltimaAsignacionEn), Ahora);

        plazo.LotesListosParaAvisar(Ahora.AddSeconds(30), TimeSpan.FromMinutes(1)).Should().BeEmpty();
        plazo.LotesListosParaAvisar(Ahora.AddSeconds(60), TimeSpan.FromMinutes(1))
            .Should().ContainSingle().Which.Should().Be(new AvisoDeLoteListo(null, 3));
        plazo.AvisoPendiente(Ahora.AddSeconds(60), TimeSpan.FromMinutes(1)).Should().Be(3);

        plazo.RegistrarAvisoDeLote(null, Ahora.AddSeconds(60));

        plazo.AsignacionesSinAvisar.Should().Be(0);
        plazo.AvisosEnviados.Should().Be(1);
        plazo.EventosPendientes.OfType<AsignacionesAvisadasAlComite>()
            .Should().ContainSingle(e => e.Cantidad == 3 && e.LoteId == null);
    }

    private static void Establecer(object objeto, string propiedad, object? valor) =>
        objeto.GetType().GetProperty(propiedad)!.GetSetMethod(nonPublic: true)!.Invoke(objeto, new[] { valor });
}

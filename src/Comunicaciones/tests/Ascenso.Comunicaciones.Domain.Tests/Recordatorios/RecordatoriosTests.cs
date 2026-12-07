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

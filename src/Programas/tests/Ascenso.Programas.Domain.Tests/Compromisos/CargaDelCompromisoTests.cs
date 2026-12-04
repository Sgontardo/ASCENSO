using Ascenso.Programas.Domain.Compromisos;

namespace Ascenso.Programas.Domain.Tests.Compromisos;

/// <summary>HU-37 tarea 2.1: cargar el compromiso y alertar su vencimiento (CA-37.1, CA-37.2, CA-37.4; FA-1, FA-3, FA-4).</summary>
public class CargaDelCompromisoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 3, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid Becario = Guid.NewGuid();

    private static CompromisoDelBecario Pendiente(int dias = 15)
    {
        var c = CompromisoDelBecario.Requerir(Guid.NewGuid(), Becario, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "Me comprometo a cumplir las condiciones.", dias, Ahora).Valor;
        c.LimpiarEventos();
        return c;
    }

    private static ArchivoFirmado Pdf(string nombre = "compromisos/b/v1.pdf") => ArchivoFirmado.Crear(nombre, "application/pdf", 2_000).Valor;

    /// <summary>El rechazo es de la HU-38; aquí se simula el estado por reflexión.</summary>
    private static void Forzar(CompromisoDelBecario c, EstadoCompromiso estado)
        => typeof(CompromisoDelBecario).GetProperty(nameof(CompromisoDelBecario.Estado))!.SetValue(c, estado);

    [Fact]
    public void CA371_Cargar_QuedaEnRevision_ConSuVersion()
    {
        var c = Pendiente();
        var version = c.Version;

        var r = c.Cargar(Becario, Pdf(), Ahora.AddDays(1));

        r.EsExito.Should().BeTrue();
        c.Estado.Should().Be(EstadoCompromiso.EnRevision);
        c.Version.Should().Be(version + 1);
        var v = c.Versiones.Should().ContainSingle().Subject;
        (v.Numero, v.Archivo.Ruta, v.CargadaEn, v.Resultado, v.MotivoDeRechazo).Should()
            .Be((1, "compromisos/b/v1.pdf", Ahora.AddDays(1), (ResultadoDeRevision?)null, (string?)null));
        var e = c.EventosDominio.OfType<CompromisoCargado>().Single();
        (e.CompromisoId, e.BecaId, e.BecarioId, e.ProgramaId, e.CoordinadorId, e.NumeroDeVersion, e.Archivo).Should()
            .Be((c.Id, c.BecaId, Becario, c.ProgramaId, c.CoordinadorId, 1, "compromisos/b/v1.pdf"));
    }

    [Fact]
    public void CA372_RecargaTrasRechazo_ConservaLaAnterior()
    {
        var c = Pendiente();
        c.Cargar(Becario, Pdf("compromisos/b/v1.pdf"), Ahora);
        Forzar(c, EstadoCompromiso.Rechazado);

        c.Cargar(Becario, Pdf("compromisos/b/v2.pdf"), Ahora.AddDays(2)).EsExito.Should().BeTrue();

        c.Versiones.Select(v => (v.Numero, v.Archivo.Ruta)).Should().Equal((1, "compromisos/b/v1.pdf"), (2, "compromisos/b/v2.pdf"));
        c.Estado.Should().Be(EstadoCompromiso.EnRevision);
    }

    [Fact]
    public void FA4_EnRevision_YAprobado_NoCargan_NiOtroBecario()
    {
        var c = Pendiente();
        c.PuedeCargar(Guid.NewGuid()).Error.Should().Be(CompromisoErrors.NoEsDelBecario);
        c.Cargar(Becario, Pdf(), Ahora);

        c.Cargar(Becario, Pdf(), Ahora).Error.Should().Be(CompromisoErrors.EnRevision);
        c.PuedeCargar(Becario).Error.Should().Be(CompromisoErrors.EnRevision);
        Forzar(c, EstadoCompromiso.Aprobado);
        c.Cargar(Becario, Pdf(), Ahora).Error.Should().Be(CompromisoErrors.YaAprobado);
        c.HabilitaDesembolsos.Should().BeTrue();
        c.Versiones.Should().HaveCount(1);
    }

    [Fact]
    public void FA3_DespuesDelLimite_TodaviaPuedeCargar()
    {
        var c = Pendiente(dias: 1);

        c.Cargar(Becario, Pdf(), Ahora.AddDays(30)).EsExito.Should().BeTrue();
    }

    [Theory]
    [InlineData("application/pdf", 10 * 1024 * 1024, true)]
    [InlineData("image/jpeg", 100, true)]
    [InlineData("image/png", 100, true)]
    [InlineData("application/msword", 100, false)]
    [InlineData("application/pdf", 10 * 1024 * 1024 + 1, false)]
    [InlineData("application/pdf", 0, false)]
    public void RD01_ArchivoFirmado_FormatosYTamano(string tipo, long tamano, bool valido)
        => ArchivoFirmado.Crear("compromisos/b/x", tipo, tamano).EsExito.Should().Be(valido);

    [Fact]
    public void ArchivoFirmado_RutaVacia_EsInvalido_YExtensionSegunElTipo()
    {
        ArchivoFirmado.Crear(" ", "application/pdf", 10).Error.Should().Be(CompromisoErrors.ArchivoInvalido);
        (ArchivoFirmado.ExtensionDe("application/pdf"), ArchivoFirmado.ExtensionDe("image/jpeg"), ArchivoFirmado.ExtensionDe("image/png"))
            .Should().Be(("pdf", "jpg", "png"));
    }

    [Fact]
    public void FA2_MotivoDelUltimoRechazo_SoloSiEstaRechazado_YEventosConSusDatos()
    {
        var c = Pendiente();
        c.MotivoDelUltimoRechazo.Should().BeNull();
        c.Cargar(Becario, Pdf(), Ahora);
        Forzar(c, EstadoCompromiso.Rechazado);
        c.MotivoDelUltimoRechazo.Should().BeNull();                                                  // la HU-38 registra el motivo
        Forzar(c, EstadoCompromiso.Rechazado);
        var sinVersiones = Pendiente();
        Forzar(sinVersiones, EstadoCompromiso.Rechazado);
        sinVersiones.MotivoDelUltimoRechazo.Should().BeNull();

        var v = c.Versiones.Single();
        (v.Id, v.CompromisoId, v.RevisadaPor, v.RevisadaEn, v.Archivo.TipoMime, v.Archivo.TamanoEnBytes).Should()
            .Be((v.Id, c.Id, (Guid?)null, (DateTimeOffset?)null, "application/pdf", 2_000L));
        System.Text.Json.JsonSerializer.Serialize(c.EventosDominio.OfType<CompromisoCargado>().Single()).Should().Contain("NumeroDeVersion");
        System.Text.Json.JsonSerializer.Serialize(new CompromisoNoEntregadoATiempo(c.Id, c.BecaId, Becario, c.ProgramaId, c.CoordinadorId, Ahora, Ahora))
            .Should().Contain("FechaLimiteDeEntrega");
        ArchivoFirmado.TiposPermitidos.Should().HaveCount(3);
        (ResultadoDeRevision.Aprobada, ResultadoDeRevision.Rechazada).Should().NotBe((ResultadoDeRevision.Rechazada, ResultadoDeRevision.Aprobada));
    }

    // ── Vencimiento (FA-3, CA-37.4) ───────────────────────────────────────────

    [Fact]
    public void CA374_Vencido_AlertaUnaSolaVez()
    {
        var c = Pendiente(dias: 1);
        var despues = c.FechaLimiteDeEntrega.AddMinutes(1);

        c.AlertarVencimiento(despues).Should().BeTrue();
        c.AlertarVencimiento(despues.AddDays(1)).Should().BeFalse();

        c.AlertaDeVencimientoEmitida.Should().BeTrue();
        c.Estado.Should().Be(EstadoCompromiso.Pendiente);
        var e = c.EventosDominio.OfType<CompromisoNoEntregadoATiempo>().Single();
        (e.CompromisoId, e.BecaId, e.BecarioId, e.ProgramaId, e.CoordinadorId, e.FechaLimiteDeEntrega).Should()
            .Be((c.Id, c.BecaId, Becario, c.ProgramaId, c.CoordinadorId, c.FechaLimiteDeEntrega));
    }

    [Fact]
    public void NoAlerta_EnPlazo_NiEnRevision_NiAprobado()
    {
        var enPlazo = Pendiente(dias: 10);
        enPlazo.AlertarVencimiento(Ahora).Should().BeFalse();

        var enRevision = Pendiente(dias: 1);
        enRevision.Cargar(Becario, Pdf(), Ahora);
        enRevision.AlertarVencimiento(Ahora.AddDays(5)).Should().BeFalse();

        var rechazado = Pendiente(dias: 1);
        Forzar(rechazado, EstadoCompromiso.Rechazado);
        rechazado.AlertarVencimiento(Ahora.AddDays(5)).Should().BeTrue();
    }
}

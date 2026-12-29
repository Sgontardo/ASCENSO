using Ascenso.Programas.Domain.Compromisos;

namespace Ascenso.Programas.Domain.Tests.Compromisos;

/// <summary>HU-38 tarea 2.1: aprobar y rechazar el compromiso (CA-38.1, CA-38.3 a CA-38.5; INV-COM-02, 03, 06).</summary>
public class RevisionDelCompromisoTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 12, 5, 14, 0, 0, TimeSpan.Zero);
    private static readonly Guid Becario = Guid.NewGuid();
    private static readonly Guid Coordinador = Guid.NewGuid();

    private static CompromisoDelBecario EnRevision()
    {
        var c = CompromisoDelBecario.Requerir(Guid.NewGuid(), Becario, Guid.NewGuid(), Guid.NewGuid(), Coordinador,
            "Me comprometo a cumplir las condiciones.", 15, Ahora.AddDays(-2)).Valor;
        c.Cargar(Becario, ArchivoFirmado.Crear("compromisos/b/v1.pdf", "application/pdf", 100).Valor, Ahora.AddDays(-1));
        c.LimpiarEventos();
        return c;
    }

    [Fact]
    public void CA381_Aprobar_QuedaAprobado_YHabilitaDesembolsos()
    {
        var c = EnRevision();
        var version = c.Version;

        c.Aprobar(Coordinador, Ahora).EsExito.Should().BeTrue();

        (c.Estado, c.HabilitaDesembolsos, c.Version).Should().Be((EstadoCompromiso.Aprobado, true, version + 1));
        var v = c.Versiones.Single();
        (v.Resultado, v.RevisadaPor, v.RevisadaEn, v.MotivoDeRechazo).Should()
            .Be((ResultadoDeRevision.Aprobada, (Guid?)Coordinador, (DateTimeOffset?)Ahora, (string?)null));
        var e = c.EventosDominio.OfType<CompromisoAprobado>().Single();
        (e.CompromisoId, e.BecaId, e.BecarioId, e.ProgramaId, e.CoordinadorId, e.OcurridoEn).Should()
            .Be((c.Id, c.BecaId, Becario, c.ProgramaId, Coordinador, Ahora));
    }

    [Fact]
    public void CA383_Rechazar_ConMotivo_SigueBloqueado()
    {
        var c = EnRevision();

        c.Rechazar(Coordinador, "  falta la firma  ", Ahora).EsExito.Should().BeTrue();

        (c.Estado, c.HabilitaDesembolsos, c.MotivoDelUltimoRechazo).Should().Be((EstadoCompromiso.Rechazado, false, "falta la firma"));
        c.Versiones.Single().Resultado.Should().Be(ResultadoDeRevision.Rechazada);
        var e = c.EventosDominio.OfType<CompromisoRechazado>().Single();
        (e.CompromisoId, e.BecaId, e.BecarioId, e.ProgramaId, e.CoordinadorId, e.Motivo, e.FechaLimiteDeEntrega).Should()
            .Be((c.Id, c.BecaId, Becario, c.ProgramaId, Coordinador, "falta la firma", c.FechaLimiteDeEntrega));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("   ")]
    public void CA384_SinMotivo_NoSeRegistra(string? motivo)
    {
        var c = EnRevision();

        c.Rechazar(Coordinador, motivo, Ahora).Error.Should().Be(CompromisoErrors.MotivoObligatorio);
        c.Estado.Should().Be(EstadoCompromiso.EnRevision);
        c.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void Rechazar_MotivoDemasiadoLargo_DevuelveError()
        => EnRevision().Rechazar(Coordinador, new string('x', 1_001), Ahora).Error.Should().Be(CompromisoErrors.MotivoDemasiadoLargo);

    [Fact]
    public void CA385_Pendiente_ODecidido_NoSeRevisa()
    {
        var pendiente = CompromisoDelBecario.Requerir(Guid.NewGuid(), Becario, Guid.NewGuid(), Guid.NewGuid(), Coordinador, "texto", 15, Ahora).Valor;
        pendiente.Aprobar(Coordinador, Ahora).Error.Should().Be(CompromisoErrors.NoEstaEnRevision);
        pendiente.Rechazar(Coordinador, "falta la firma", Ahora).Error.Should().Be(CompromisoErrors.NoEstaEnRevision);

        var aprobado = EnRevision();
        aprobado.Aprobar(Coordinador, Ahora);
        aprobado.Aprobar(Coordinador, Ahora).Error.Should().Be(CompromisoErrors.NoEstaEnRevision);
        aprobado.Rechazar(Coordinador, "tarde", Ahora).Error.Should().Be(CompromisoErrors.NoEstaEnRevision);
    }

    [Fact]
    public void RechazadoYRecargado_SeRevisaLaUltimaVersion()
    {
        var c = EnRevision();
        c.Rechazar(Coordinador, "falta la firma", Ahora);
        c.Cargar(Becario, ArchivoFirmado.Crear("compromisos/b/v2.pdf", "application/pdf", 100).Valor, Ahora.AddDays(1));

        c.Aprobar(Coordinador, Ahora.AddDays(2));

        c.Versiones.Select(v => v.Resultado).Should().Equal(ResultadoDeRevision.Rechazada, ResultadoDeRevision.Aprobada);
        c.MotivoDelUltimoRechazo.Should().BeNull();
    }
}

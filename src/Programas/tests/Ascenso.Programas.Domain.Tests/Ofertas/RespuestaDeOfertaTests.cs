using Ascenso.Programas.Domain.Becarios;
using Ascenso.Programas.Domain.Compromisos;
using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Domain.Tests.Ofertas;

/// <summary>HU-35 tarea 2.1: aceptar y rechazar la oferta; becario y compromiso (CA-35.1 a CA-35.6, FA-1 a FA-5).</summary>
public class RespuestaDeOfertaTests
{
    // Emitida el 30-nov-2026 a las 10:00 de Caracas con 10 días: límite 10-dic-2026 23:59:59 (Caracas).
    private static readonly DateTimeOffset Emision = new(2026, 11, 30, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset AntesDelLimite = new(2026, 12, 10, 23, 59, 0, TimeSpan.FromHours(-4));
    private static readonly DateTimeOffset DespuesDelLimite = new(2026, 12, 11, 0, 5, 0, TimeSpan.FromHours(-4));
    private static readonly Guid Postulante = Guid.NewGuid();

    private static OfertaDeBeca Oferta(bool exigeCompromiso = false)
    {
        var o = OfertaDeBeca.Emitir(Guid.NewGuid(),
            new DatosDeOferta(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Postulante, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), OrigenDeOferta.Ranking),
            TipoCobertura.Parcial, 1_200m, Dinero.Crear(600m).Valor, 4, ["Promedio mínimo: 15"], exigeCompromiso, 10,
            ReferenciaDeArchivo.Crear("cartas/p/o.pdf", "application/pdf", 100).Valor, Guid.NewGuid(), Emision).Valor;
        o.LimpiarEventos();
        return o;
    }

    // ── Aceptar ───────────────────────────────────────────────────────────────

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void CA351_CA352_Aceptar_QuedaAceptada_ConLaBecaParaElArea5(bool exigeCompromiso)
    {
        var o = Oferta(exigeCompromiso);
        var beca = Guid.NewGuid();
        var becario = Guid.NewGuid();
        var version = o.Version;

        var r = o.Aceptar(Postulante, VerificacionDeDobleBeneficio.Permitida, beca, becario, AntesDelLimite);

        r.EsExito.Should().BeTrue();
        (o.Estado, o.BecaId, o.RespondidaEn, o.Version).Should().Be((EstadoOferta.Aceptada, (Guid?)beca, (DateTimeOffset?)AntesDelLimite, version + 1));
        var e = o.EventosDominio.OfType<OfertaAceptada>().Single();
        (e.OfertaId, e.BecaId, e.BecarioId, e.PostulanteId, e.MontoPorPeriodo, e.DuracionEnPeriodos, e.ExigeCompromiso).Should()
            .Be((o.Id, beca, becario, Postulante, 600m, 4, exigeCompromiso));
        (e.ProgramaId, e.PostulacionId, e.PeriodoAcademicoId).Should().Be((o.ProgramaId, o.PostulacionId, o.PeriodoAcademicoId));
        e.UniversidadId.Should().Be(o.UniversidadId);
        e.Condiciones.Should().Equal("Promedio mínimo: 15");
    }

    [Fact]
    public void CA354_FueraDePlazo_NoAceptaNiRechaza()
    {
        var o = Oferta();

        o.Aceptar(Postulante, VerificacionDeDobleBeneficio.Permitida, Guid.NewGuid(), Guid.NewGuid(), DespuesDelLimite).Error.Should().Be(OfertaErrors.Vencida);
        o.Rechazar(Postulante, null, DespuesDelLimite).Error.Should().Be(OfertaErrors.Vencida);
        o.Estado.Should().Be(EstadoOferta.Emitida);
        o.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void CA356_DobleBeneficio_NoAcepta_YSigueEmitida()
    {
        var o = Oferta();
        var impide = new VerificacionDeDobleBeneficio(true, ReglaDeDobleBeneficio.B, new BecaVigente(Guid.NewGuid(), Guid.NewGuid(), true));

        o.Aceptar(Postulante, impide, Guid.NewGuid(), Guid.NewGuid(), AntesDelLimite).Error.Should().Be(OfertaErrors.DobleBeneficio);
        o.Estado.Should().Be(EstadoOferta.Emitida);
    }

    [Fact]
    public void OfertaAjena_NoSeResponde()
    {
        var o = Oferta();

        o.Aceptar(Guid.NewGuid(), VerificacionDeDobleBeneficio.Permitida, Guid.NewGuid(), Guid.NewGuid(), AntesDelLimite).Error.Should().Be(OfertaErrors.NoEsDelPostulante);
        o.Rechazar(Guid.NewGuid(), null, AntesDelLimite).Error.Should().Be(OfertaErrors.NoEsDelPostulante);
    }

    [Fact]
    public void FA5_RespuestaRepetida_NoTieneEfecto_EInformaElEstado()
    {
        var o = Oferta();
        o.Aceptar(Postulante, VerificacionDeDobleBeneficio.Permitida, Guid.NewGuid(), Guid.NewGuid(), AntesDelLimite);
        o.LimpiarEventos();

        var r = o.Rechazar(Postulante, "Cambié de opinión", AntesDelLimite);

        r.Error.Codigo.Should().Be(OfertaErrors.CodigoYaRespondida);
        r.Error.Detalles.Should().ContainSingle(d => d.Codigo == "estado" && d.Elemento == "Aceptada");
        o.Estado.Should().Be(EstadoOferta.Aceptada);
        o.EventosDominio.Should().BeEmpty();
        o.Aceptar(Postulante, VerificacionDeDobleBeneficio.Permitida, Guid.NewGuid(), Guid.NewGuid(), AntesDelLimite).Error.Codigo
            .Should().Be(OfertaErrors.CodigoYaRespondida);
    }

    // ── Rechazar (FA-2) ───────────────────────────────────────────────────────

    [Fact]
    public void CA353_Rechazar_ConMotivo()
    {
        var o = Oferta();

        o.Rechazar(Postulante, "  Acepté otra beca  ", AntesDelLimite).EsExito.Should().BeTrue();

        (o.Estado, o.MotivoDeRechazo, o.BecaId).Should().Be((EstadoOferta.Rechazada, "Acepté otra beca", (Guid?)null));
        var e = o.EventosDominio.OfType<OfertaRechazada>().Single();
        (e.OfertaId, e.ProgramaId, e.CicloId, e.PostulacionId, e.PostulanteId, e.Motivo).Should()
            .Be((o.Id, o.ProgramaId, o.CicloId, o.PostulacionId, Postulante, "Acepté otra beca"));
    }

    [Fact]
    public void Rechazar_SinMotivo_OMotivoDemasiadoLargo()
    {
        var o = Oferta();
        o.Rechazar(Postulante, new string('x', 501), AntesDelLimite).Error.Should().Be(OfertaErrors.MotivoDemasiadoLargo);

        o.Rechazar(Postulante, "   ", AntesDelLimite).EsExito.Should().BeTrue();
        o.MotivoDeRechazo.Should().BeNull();
    }

    // ── Becario y compromiso ──────────────────────────────────────────────────

    [Fact]
    public void Becario_Habilitar()
    {
        var oferta = Guid.NewGuid();
        var usuario = Guid.NewGuid();

        var b = Becario.Habilitar(Postulante, usuario, " V-12345678 ", oferta, AntesDelLimite).Valor;

        (b.PostulanteId, b.UsuarioId, b.Identificacion, b.OfertaDeOrigenId, b.HabilitadoEn).Should()
            .Be((Postulante, usuario, "V-12345678", oferta, AntesDelLimite));
        b.Id.Should().NotBeEmpty();
        var e = b.EventosDominio.OfType<BecarioHabilitado>().Single();
        (e.BecarioId, e.PostulanteId, e.UsuarioId, e.OfertaId).Should().Be((b.Id, Postulante, usuario, oferta));
        Becario.Habilitar(Postulante, usuario, " ", oferta, AntesDelLimite).Error.Should().Be(BecarioErrors.IdentificacionRequerida);
        Becario.Habilitar(Guid.Empty, usuario, "V-1", oferta, AntesDelLimite).Error.Should().Be(BecarioErrors.DatosIncompletos);
    }

    [Fact]
    public void CA352_CompromisoRequerido_PendienteYSinDesembolsos()
    {
        var beca = Guid.NewGuid();

        var c = CompromisoDelBecario.Requerir(beca, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            "Me comprometo a cumplir las condiciones.", 15, AntesDelLimite).Valor;

        c.Estado.Should().Be(EstadoCompromiso.Pendiente);
        c.HabilitaDesembolsos.Should().BeFalse();
        c.FechaLimiteDeEntrega.Should().Be(new DateTimeOffset(2026, 12, 25, 23, 59, 59, TimeSpan.FromHours(-4)));
        c.TextoDeObligaciones.Should().Be("Me comprometo a cumplir las condiciones.");
        var e = c.EventosDominio.OfType<CompromisoRequerido>().Single();
        (e.CompromisoId, e.BecaId, e.FechaLimiteDeEntrega).Should().Be((c.Id, beca, c.FechaLimiteDeEntrega));
        (e.BecarioId, e.OfertaId, e.ProgramaId, e.CoordinadorId).Should().Be((c.BecarioId, c.OfertaId, c.ProgramaId, c.CoordinadorId));
    }

    [Fact]
    public void Compromiso_DatosInvalidos()
    {
        CompromisoDelBecario.Requerir(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "texto", 0, AntesDelLimite)
            .Error.Should().Be(CompromisoErrors.PlazoInvalido);
        CompromisoDelBecario.Requerir(Guid.Empty, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "texto", 5, AntesDelLimite)
            .Error.Should().Be(CompromisoErrors.DatosIncompletos);
        CompromisoDelBecario.Requerir(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), " ", 5, AntesDelLimite)
            .Error.Should().Be(CompromisoErrors.TextoRequerido);
    }
}

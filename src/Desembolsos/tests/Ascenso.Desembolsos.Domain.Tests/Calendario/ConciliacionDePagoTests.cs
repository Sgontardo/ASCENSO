using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

/// <summary>HU-43 decisión 4: registro de un pago confirmado después del cambio de estado de la beca.</summary>
public class ConciliacionDePagoTests
{
    private static readonly DateTimeOffset Cambio = new(2026, 2, 20, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Confirmado = new(2026, 2, 20, 14, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Detectado = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);

    private static ConciliacionDePago Detectar() => ConciliacionDePago.Detectar(
        CalendarioDePrueba.Beca, DatosDePrueba.Becario, DesembolsoId.Nuevo(),
        Dinero.Crear(300m, "USD").Valor, EstadoDeBecaParaCalendario.Revocada, Cambio, Confirmado, Detectado);

    [Fact]
    public void Detectar_deja_la_conciliacion_pendiente_y_registra_el_evento()
    {
        var c = Detectar();

        c.Pendiente.Should().BeTrue();
        c.EstadoDeLaBeca.Should().Be(EstadoDeBecaParaCalendario.Revocada);
        c.ConfirmadoEn.Should().Be(Confirmado);
        c.InstanteDelCambio.Should().Be(Cambio);

        var evento = c.EventosPendientes.OfType<PagoPosteriorAlCambioDeEstado>().Should().ContainSingle().Subject;
        evento.BecaId.Should().Be(CalendarioDePrueba.Beca);
        evento.DesembolsoId.Should().Be(c.DesembolsoId);
        evento.Monto.Should().Be(300m);
        evento.Moneda.Should().Be("USD");
        evento.EstadoDeLaBeca.Should().Be("Revocada");
        evento.OcurridoEn.Should().Be(Detectado);
    }

    [Fact]
    public void Un_pago_confirmado_antes_del_cambio_no_es_posterior()
    {
        ConciliacionDePago.EsPosterior(confirmadoEn: Cambio.AddMinutes(-1), instanteDelCambio: Cambio)
            .Should().BeFalse();
        ConciliacionDePago.EsPosterior(confirmadoEn: Cambio, instanteDelCambio: Cambio).Should().BeFalse();
        ConciliacionDePago.EsPosterior(confirmadoEn: Cambio.AddSeconds(1), instanteDelCambio: Cambio)
            .Should().BeTrue();
    }

    [Theory]
    [InlineData(EstadoDeBecaParaCalendario.Suspendida, true)]
    [InlineData(EstadoDeBecaParaCalendario.Revocada, true)]
    [InlineData(EstadoDeBecaParaCalendario.Concluida, true)]
    [InlineData(EstadoDeBecaParaCalendario.Activa, false)]
    [InlineData(EstadoDeBecaParaCalendario.Renovada, false)]
    [InlineData(EstadoDeBecaParaCalendario.Otorgada, false)]
    public void Solo_suspension_revocacion_y_conclusion_concilian(EstadoDeBecaParaCalendario estado, bool concilia) =>
        ConciliacionDePago.EstadoConcilia(estado).Should().Be(concilia);
}
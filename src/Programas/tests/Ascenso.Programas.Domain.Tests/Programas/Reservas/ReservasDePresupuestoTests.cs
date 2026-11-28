using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Events;
using Ascenso.Programas.Domain.Programas.Reservas;
using static Ascenso.Programas.Domain.Tests.Programas.Configuraciones.ConfiguracionDePrueba;

namespace Ascenso.Programas.Domain.Tests.Programas.Reservas;

/// <summary>
/// HU-33 tarea 2.1: reservar y liberar presupuesto y cupo (CA-33.1 a CA-33.6, FA-1, FA-2, FA-4; RI-33.1 a RI-33.3).
/// </summary>
public class ReservasDePresupuestoTests
{
    private static readonly Guid Periodo = Guid.NewGuid();

    /// <summary>Programa Vigente con presupuesto total y cupo dados.</summary>
    private static ProgramaDeBeca Vigente(decimal presupuesto = 5_000m, int cupo = 1)
    {
        var programa = ProgramaDeBeca.Registrar(
            NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(cupo).Valor, DuracionEnPeriodos.Crear(4).Valor, false, true, CoordinadorId,
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(presupuesto).Valor)], Ahora).Valor;
        ForzarEstado(programa, EstadoPrograma.Vigente);
        programa.LimpiarEventos();
        return programa;
    }

    private static SolicitudDeReserva Oferta(decimal monto, Guid? origen = null, Guid? operacion = null)
        => new(OrigenDeReserva.Oferta, origen ?? Guid.NewGuid(), Periodo, monto, operacion ?? Guid.NewGuid());

    private static SolicitudDeReserva Renovacion(decimal monto)
        => new(OrigenDeReserva.Renovacion, Guid.NewGuid(), Periodo, monto, Guid.NewGuid());

    // ── Reservar (CA-33.1) ────────────────────────────────────────────────────

    [Fact]
    public void CA331_ReservaValida_BajaElDisponibleYOcupaElCupo()
    {
        var p = Vigente(5_000m, cupo: 1);
        var versionAntes = p.VersionDeRevision;

        var r = p.Reservar(Oferta(1_200m), Ahora);

        r.EsExito.Should().BeTrue();
        r.Valor.Aceptada.Should().BeTrue();
        r.Valor.Disponible.Should().Be(3_800m);
        r.Valor.CupoDisponible.Should().Be(0);
        p.Disponible.Valor.Should().Be(3_800m);
        p.Comprometido.Valor.Should().Be(1_200m);
        p.CupoDisponible.Should().Be(0);
        p.VersionDeRevision.Should().Be(versionAntes + 1);
        var e = p.EventosDominio.OfType<PresupuestoReservado>().Single();
        (e.Monto, e.Disponible, e.Origen).Should().Be((1_200m, 3_800m, nameof(OrigenDeReserva.Oferta)));
        p.Reservas.Single().Id.Should().Be(r.Valor.ReservaId!.Value);
    }

    [Fact]
    public void Renovacion_NoOcupaCupo()
    {
        var p = Vigente(5_000m, cupo: 1);
        p.Reservar(Oferta(1_000m), Ahora);

        var r = p.Reservar(Renovacion(1_000m), Ahora);

        r.Valor.Aceptada.Should().BeTrue();
        p.CupoDisponible.Should().Be(0);
        p.Disponible.Valor.Should().Be(3_000m);
    }

    // ── Rechazos (FA-1, FA-2) ─────────────────────────────────────────────────

    [Fact]
    public void CA332_MontoExcesivo_SeRechazaInformandoElDisponible_YDejaEvento()
    {
        var p = Vigente(1_000m, cupo: 5);

        var r = p.Reservar(Oferta(1_200m), Ahora);

        r.EsExito.Should().BeTrue();
        r.Valor.Aceptada.Should().BeFalse();
        r.Valor.Motivo.Should().Be(MotivoDeRechazo.PresupuestoInsuficiente);
        (r.Valor.MontoSolicitado, r.Valor.Disponible).Should().Be((1_200m, 1_000m));
        p.Reservas.Should().BeEmpty();
        p.Disponible.Valor.Should().Be(1_000m);
        var e = p.EventosDominio.OfType<ReservaDePresupuestoRechazada>().Single();
        (e.MontoSolicitado, e.Disponible, e.Motivo).Should().Be((1_200m, 1_000m, nameof(MotivoDeRechazo.PresupuestoInsuficiente)));
    }

    [Fact]
    public void CA333_SinCupo_SeRechaza()
    {
        var p = Vigente(10_000m, cupo: 1);
        p.Reservar(Oferta(1_000m), Ahora);
        p.LimpiarEventos();

        var r = p.Reservar(Oferta(1_000m), Ahora);

        r.Valor.Aceptada.Should().BeFalse();
        r.Valor.Motivo.Should().Be(MotivoDeRechazo.SinCupoDisponible);
        p.EventosDominio.OfType<ReservaDePresupuestoRechazada>().Should().ContainSingle();
    }

    [Fact]
    public void MontoIgualAlDisponible_SeAcepta()
        => Vigente(1_000m).Reservar(Oferta(1_000m), Ahora).Valor.Disponible.Should().Be(0m);

    // ── Errores de entrada ────────────────────────────────────────────────────

    [Fact]
    public void ProgramaNoVigente_SeRechazaSinEvento()
    {
        var p = Vigente();
        ForzarEstado(p, EstadoPrograma.EnConfiguracion);

        p.Reservar(Oferta(100m), Ahora).Error.Should().Be(ProgramaErrors.NoVigente);
        p.EventosDominio.Should().BeEmpty();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(1.001)]
    public void MontoInvalido_SeRechaza(decimal monto)
        => Vigente().Reservar(Oferta(monto), Ahora).Error.Should().Be(ReservaErrors.MontoInvalido);

    [Fact]
    public void OrigenBeca_OPeriodoVacio_SeRechazan()
    {
        var p = Vigente();

        p.Reservar(new SolicitudDeReserva(OrigenDeReserva.Beca, Guid.NewGuid(), Periodo, 1m, Guid.NewGuid()), Ahora)
            .Error.Should().Be(ReservaErrors.OrigenInvalido);
        p.Reservar(new SolicitudDeReserva(OrigenDeReserva.Oferta, Guid.NewGuid(), Guid.Empty, 1m, Guid.NewGuid()), Ahora)
            .Error.Should().Be(ReservaErrors.PeriodoRequerido);
        p.Reservar(new SolicitudDeReserva(OrigenDeReserva.Oferta, Guid.Empty, Periodo, 1m, Guid.NewGuid()), Ahora)
            .Error.Should().Be(ReservaErrors.OrigenRequerido);
    }

    [Fact]
    public void RI331_OrigenConReservaVigente_SeRechaza()
    {
        var p = Vigente(5_000m, cupo: 3);
        var oferta = Guid.NewGuid();
        p.Reservar(Oferta(1_000m, oferta), Ahora);

        p.Reservar(Oferta(500m, oferta), Ahora).Error.Should().Be(ReservaErrors.OrigenYaReservado);
    }

    [Fact]
    public void MismaOperacion_DevuelveLaMismaReservaSinOtroEvento()
    {
        var p = Vigente(5_000m, cupo: 3);
        var operacion = Guid.NewGuid();
        var oferta = Guid.NewGuid();
        var primera = p.Reservar(Oferta(1_000m, oferta, operacion), Ahora).Valor;
        p.LimpiarEventos();

        var segunda = p.Reservar(Oferta(1_000m, oferta, operacion), Ahora).Valor;

        segunda.ReservaId.Should().Be(primera.ReservaId);
        segunda.Aceptada.Should().BeTrue();
        p.Reservas.Should().ContainSingle();
        p.EventosDominio.Should().BeEmpty();
        p.Disponible.Valor.Should().Be(4_000m);
    }

    // ── Liberar (FA-4, CA-33.5) ───────────────────────────────────────────────

    [Fact]
    public void CA335_Liberar_BajaElComprometidoYSubeElCupo()
    {
        var p = Vigente(5_000m, cupo: 1);
        var oferta = Guid.NewGuid();
        p.Reservar(Oferta(1_200m, oferta), Ahora);
        p.LimpiarEventos();

        var r = p.Liberar(oferta, Guid.NewGuid(), Ahora);

        r.EsExito.Should().BeTrue();
        r.Valor.Should().Be(1_200m);
        p.Comprometido.Valor.Should().Be(0m);
        p.CupoDisponible.Should().Be(1);
        p.Disponible.Valor.Should().Be(5_000m);
        p.Reservas.Single().Estado.Should().Be(EstadoDeReserva.Liberada);
        var e = p.EventosDominio.OfType<PresupuestoLiberado>().Single();
        (e.OrigenId, e.Monto).Should().Be((oferta, 1_200m));
    }

    [Fact]
    public void LiberarDosVeces_NoRepiteElEfecto()
    {
        var p = Vigente(5_000m, cupo: 2);
        var oferta = Guid.NewGuid();
        p.Reservar(Oferta(1_200m, oferta), Ahora);
        p.Reservar(Oferta(800m), Ahora);
        p.Liberar(oferta, Guid.NewGuid(), Ahora);
        p.LimpiarEventos();

        var r = p.Liberar(oferta, Guid.NewGuid(), Ahora);

        r.Valor.Should().Be(0m);
        p.Comprometido.Valor.Should().Be(800m);
        p.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void LiberarOrigenSinReserva_NoEncontrada()
        => Vigente().Liberar(Guid.NewGuid(), Guid.NewGuid(), Ahora).Error.Should().Be(ReservaErrors.NoEncontrada);

    [Fact]
    public void TrasLiberar_ElOrigenPuedeReservarOtraVez()
    {
        var p = Vigente(5_000m, cupo: 1);
        var oferta = Guid.NewGuid();
        p.Reservar(Oferta(1_200m, oferta), Ahora);
        p.Liberar(oferta, Guid.NewGuid(), Ahora);

        p.Reservar(Oferta(1_000m, oferta), Ahora).Valor.Aceptada.Should().BeTrue();
        p.Disponible.Valor.Should().Be(4_000m);
    }

    // ── CA-33.6 y relación con los ajustes (CA-29.5) ──────────────────────────

    [Fact]
    public void CA336_SecuenciaDeReservasYLiberaciones_DisponibleNuncaNegativo()
    {
        var p = Vigente(3_000m, cupo: 10);
        var aleatorio = new Random(33);
        var vigentes = new List<Guid>();

        for (var i = 0; i < 200; i++)
        {
            if (vigentes.Count > 0 && aleatorio.Next(3) == 0)
            {
                var origen = vigentes[aleatorio.Next(vigentes.Count)];
                p.Liberar(origen, Guid.NewGuid(), Ahora);
                vigentes.Remove(origen);
            }
            else
            {
                var origen = Guid.NewGuid();
                var r = p.Reservar(Oferta(aleatorio.Next(1, 1_500), origen), Ahora);
                if (r.Valor.Aceptada) vigentes.Add(origen);
            }

            p.Disponible.Valor.Should().BeGreaterThanOrEqualTo(0m);
            p.CupoDisponible.Should().BeGreaterThanOrEqualTo(0);
        }
    }

    [Fact]
    public void AjusteNegativo_NoPuedeRetirarLoComprometido()
    {
        var p = Vigente(5_000m, cupo: 1);
        p.Reservar(Oferta(4_000m), Ahora);

        var r = p.RegistrarAjuste(p.Aportes.Single().Id, MontoDeAjuste.Crear(-1_500m).Valor,
            Justificacion.Crear("Retiro parcial del donante").Valor, Guid.NewGuid(), Ahora);

        r.Error.Should().Be(ProgramaErrors.DisponibleInsuficiente);
    }
}

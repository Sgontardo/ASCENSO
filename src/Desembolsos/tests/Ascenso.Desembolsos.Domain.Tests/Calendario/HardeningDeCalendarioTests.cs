using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using FluentAssertions;
using Xunit;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.ConfirmacionDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

public sealed class HardeningDeCalendarioTests
{
    [Fact]
    public void CancelarPendientesPorFinDeBeca_con_devolucion_parcial_emite_solo_monto_devuelto()
    {
        var cal = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Pagado));
        var id = cal.Desembolsos[0].Id;
        cal.RegistrarDevolucion(
            id,
            Dinero.Crear(100m, "USD").Valor,
            MotivoDeDevolucion.Crear("Devolución parcial").Valor,
            "REF-DEV-1",
            new DateOnly(2026, 3, 20),
            CalendarioDePrueba.Ahora).EsExito.Should().BeTrue();
        cal.ExtraerEventos();

        var resultado = cal.CancelarPendientesPorFinDeBeca(CausaDeCancelacion.Revocacion, CalendarioDePrueba.Ahora.AddDays(1));

        resultado.EsExito.Should().BeTrue();
        var cancelado = cal.EventosPendientes.OfType<DesembolsoCancelado>().Should().ContainSingle().Subject;
        cancelado.Monto.Should().Be(100m);
        cancelado.Periodo.Should().Be(cal.Periodo.Codigo);
    }

    [Fact]
    public void Reprogramar_con_beca_revocada_incluye_periodo_en_DesembolsoCancelado()
    {
        var cal = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var id = cal.Desembolsos[0].Id;
        cal.RegistrarFalla(id, MotivoDeFalla.Crear("Cuenta cerrada").Valor, new DateOnly(2026, 3, 5), CalendarioDePrueba.Ahora)
            .EsExito.Should().BeTrue();
        cal.ExtraerEventos();

        var resultado = cal.Reprogramar(
            id, new DateOnly(2026, 4, 20), null,
            Beca(EstadoDeBecaParaCalendario.Revocada), CalendarioDePrueba.Ahora.AddDays(1));

        resultado.EsExito.Should().BeTrue();
        var cancelado = cal.EventosPendientes.OfType<DesembolsoCancelado>().Should().ContainSingle().Subject;
        cancelado.Periodo.Should().Be(cal.Periodo.Codigo);
    }

    [Fact]
    public void ValidarConfirmacion_rechaza_destinatario_becario_distinto_al_de_la_beca()
    {
        var cal = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var id = cal.Desembolsos[0].Id;
        var pagoOtroBecario = Pago(destinatario: Destinatario.ParaBecario(BecarioId.Nuevo()));

        var resultado = cal.ValidarConfirmacion(id, pagoOtroBecario, confirmaPagoParcial: false, CalendarioDePrueba.Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().StartWith("Validacion.");
    }
}

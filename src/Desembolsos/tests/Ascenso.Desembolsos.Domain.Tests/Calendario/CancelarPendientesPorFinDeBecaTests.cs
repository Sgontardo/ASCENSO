using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.ConfirmacionDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

public class CancelarPendientesPorFinDeBecaTests
{
    [Theory]
    [InlineData(CausaDeCancelacion.Revocacion)]
    [InlineData(CausaDeCancelacion.Conclusion)]
    public void CancelarPendientes_PorFinDeBeca_PreservaPagadoYEmitePorPendientes(CausaDeCancelacion causa)
    {
        var cal = CalendarioDePrueba.Rehidratado((600m, EstadoDesembolso.Pagado),
            (300m, EstadoDesembolso.Programado), (300m, EstadoDesembolso.Programado));
        Assert.True(cal.CancelarPendientesPorFinDeBeca(causa, CalendarioDePrueba.Ahora).EsExito);
        Assert.True(cal.CancelarPendientesPorFinDeBeca(causa, CalendarioDePrueba.Ahora).EsExito);
        Assert.Equal(EstadoDesembolso.Pagado, cal.Desembolsos[0].Estado);
        Assert.Equal(2, cal.Desembolsos.Count(x => x.Estado == EstadoDesembolso.Cancelado));
        Assert.Equal(600m, cal.EventosPendientes.OfType<DesembolsoCancelado>().Sum(x => x.Monto));
    }

    [Theory]
    [InlineData(EstadoDesembolso.Fallido)]
    [InlineData(EstadoDesembolso.Devuelto)]
    [InlineData(EstadoDesembolso.Detenido)]
    public void CancelarPendientes_ConCuotasProgramadas_CancelaPendientes(EstadoDesembolso estado)
    {
        var cal = CalendarioDePrueba.Rehidratado((300m, estado));
        Assert.True(cal.CancelarPendientesPorFinDeBeca(CausaDeCancelacion.PeriodoCerrado, CalendarioDePrueba.Ahora).EsFallo);
        cal.CancelarPendientesPorFinDeBeca(CausaDeCancelacion.Conclusion, CalendarioDePrueba.Ahora);
        Assert.Equal(EstadoDesembolso.Cancelado, cal.Desembolsos[0].Estado);
        Assert.Single(cal.EventosPendientes);
    }

    [Fact]
    public void CancelarPendientes_ConOrigenResuelto_ConservaOrigen()
    {
        var cal = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var id = cal.Desembolsos[0].Id;
        cal.RegistrarFalla(id, MotivoDeFalla.Crear("Rechazo bancario").Valor, new(2026, 3, 5), CalendarioDePrueba.Ahora);
        cal.Reprogramar(id, new(2026, 12, 15), null, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora);
        cal.ExtraerEventos();
        cal.CancelarPendientesPorFinDeBeca(CausaDeCancelacion.Revocacion, CalendarioDePrueba.Ahora);
        Assert.Equal(EstadoDesembolso.Fallido, cal.Desembolsos[0].Estado);
        Assert.Equal(EstadoDesembolso.Cancelado, cal.Desembolsos[1].Estado);
        Assert.Single(cal.EventosPendientes);
    }
}

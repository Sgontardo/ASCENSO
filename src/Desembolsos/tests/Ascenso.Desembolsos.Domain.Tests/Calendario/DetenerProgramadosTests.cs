using Ascenso.Desembolsos.Domain.Calendario;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.CalendarioDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

public class DetenerProgramadosTests
{
    [Fact]
    public void Detiene_solo_programados_una_vez_y_conserva_el_tope()
    {
        var c = Rehidratado((200, EstadoDesembolso.Programado), (400, EstadoDesembolso.Programado),
            (100, EstadoDesembolso.Pagado), (250, EstadoDesembolso.Detenido));
        var ids = c.Desembolsos.Take(2).Select(d => d.Id).ToArray();
        var antes = c.Desembolsos.Sum(d => d.MontoQueCuentaEnElTope().Monto);
        c.DetenerProgramados(Ahora);
        c.DetenerProgramados(Ahora);
        c.Desembolsos.Select(d => d.Estado).Should().Equal(EstadoDesembolso.Detenido,
            EstadoDesembolso.Detenido, EstadoDesembolso.Pagado, EstadoDesembolso.Detenido);
        c.Desembolsos.Sum(d => d.MontoQueCuentaEnElTope().Monto).Should().Be(antes);
        c.EventosPendientes.Should().AllBeOfType<DesembolsoDetenido>();
        c.EventosPendientes.Cast<DesembolsoDetenido>().Select(e => e.DesembolsoId).Should().Equal(ids);
    }
}

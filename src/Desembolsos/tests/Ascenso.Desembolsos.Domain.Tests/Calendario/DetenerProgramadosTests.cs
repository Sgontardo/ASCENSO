using Ascenso.Desembolsos.Domain.Calendario;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.CalendarioDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

public class DetenerProgramadosTests
{
    [Theory]
    [InlineData("2026-I", EstadoDesembolso.Programado, 2)]
    [InlineData("2026-2", EstadoDesembolso.Cancelado, 2)]
    [InlineData("2025-2", EstadoDesembolso.Detenido, 0)]
    public void ReanudarDesembolsos_AlReactivarBeca_ReanudaSoloDetenidos(string codigo, EstadoDesembolso esperado, int eventos)
    {
        var c = Rehidratado((200, EstadoDesembolso.Detenido), (300, EstadoDesembolso.Detenido),
            (100, EstadoDesembolso.Pagado), (100, EstadoDesembolso.Fallido), (100, EstadoDesembolso.Devuelto));
        var hoy = new DateOnly(2026, 6, 30);
        for (int i = 0; i < 2; i++)
            c.ReanudarDetenidos(Ascenso.Desembolsos.Domain.Comun.PeriodoAcademico.Crear(codigo).Valor, hoy, Ahora).EsExito.Should().BeTrue();
        c.Desembolsos.Select(x => x.Estado).Should().Equal(esperado, esperado, EstadoDesembolso.Pagado,
            EstadoDesembolso.Fallido, EstadoDesembolso.Devuelto);
        c.EventosPendientes.Should().HaveCount(eventos);
        if (esperado == EstadoDesembolso.Programado)
            c.Desembolsos.First().FechaProgramada.Should().Be(hoy);
    }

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

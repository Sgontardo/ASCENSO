using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using static Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas.BecaDePrueba;

namespace Ascenso.GestionDeBecas.Domain.Tests.CicloDeVida.Becas;

public class RenovacionTests
{
    [Fact]
    public void Aprobar_exige_reserva_y_actualiza_el_periodo_una_sola_vez()
    {
        var beca = Otorgada();
        beca.Activar(Decision());
        var periodoId = Guid.NewGuid();
        var periodo = PeriodoAcademico.Crear("2028-1").Valor;
        var monto = beca.MontoAprobadoDelPeriodo;
        var ventana = new VentanaDeRenovacion(beca.ProgramaId, periodoId, periodo, Ahora.AddDays(-1), Ahora.AddDays(1));
        var solicitud = beca.SolicitarRenovacion(Guid.NewGuid(), ventana, monto, Decision()).Valor;

        beca.SolicitarRenovacion(Guid.NewGuid(), ventana, monto, Decision()).EsFallo.Should().BeTrue();
        beca.AprobarRenovacion(solicitud, true, 16, 15, false, Decision()).EsFallo.Should().BeTrue();
        var reservaId = Guid.NewGuid();
        solicitud.ConfirmarReserva(reservaId).EsExito.Should().BeTrue();
        solicitud.ConfirmarReserva(reservaId).EsExito.Should().BeTrue();
        solicitud.ConfirmarReserva(Guid.NewGuid()).EsFallo.Should().BeTrue();
        beca.AprobarRenovacion(solicitud, true, 14, 15, false, Decision()).EsFallo.Should().BeTrue();
        beca.AprobarRenovacion(solicitud, true, 16, 15, true, Decision()).EsFallo.Should().BeTrue();
        beca.AprobarRenovacion(solicitud, true, 16, 15, false, Decision()).EsExito.Should().BeTrue();
        beca.AprobarRenovacion(solicitud, true, 16, 15, false, Decision()).EsFallo.Should().BeTrue();

        solicitud.Estado.Should().Be(EstadoDeRenovacion.Aprobada);
        beca.Estado.Should().Be(EstadoBeca.Renovada);
        beca.PeriodoAcademicoId.Should().Be(periodoId);
        beca.PeriodosCubiertos.Should().Be(2);
        beca.VersionDeEstado.Should().Be(3);
    }

    [Fact]
    public void Solicitar_fuera_de_la_ventana_falla()
    {
        var beca = Otorgada();
        beca.Activar(Decision());
        var ventana = new VentanaDeRenovacion(beca.ProgramaId, Guid.NewGuid(), PeriodoAcademico.Crear("2028-1").Valor,
            Ahora.AddDays(-2), Ahora.AddDays(-1));

        beca.SolicitarRenovacion(Guid.NewGuid(), ventana, beca.MontoAprobadoDelPeriodo, Decision())
            .EsFallo.Should().BeTrue();
    }
}

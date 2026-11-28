using System.Reflection;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Reservas;
using static Ascenso.Programas.Domain.Tests.Programas.Configuraciones.ConfiguracionDePrueba;

namespace Ascenso.Programas.Domain.Tests.Programas.Reservas;

/// <summary>HU-32 tarea 2.1: cifras del programa (CA-32.1, CA-32.2, CA-32.3).</summary>
public class CifrasDelPresupuestoTests
{
    private static readonly Guid Periodo = Guid.NewGuid();

    private static ProgramaDeBeca Vigente(decimal presupuesto, int cupo)
    {
        var p = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(cupo).Valor, DuracionEnPeriodos.Crear(4).Valor, false, true, CoordinadorId,
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(presupuesto).Valor)], Ahora).Valor;
        ForzarEstado(p, EstadoPrograma.Vigente);
        return p;
    }

    /// <summary>
    /// Las becas (HU-35) y los desembolsos (Área 4) todavía no tienen operación propia: se simulan por reflexión,
    /// como el estado Vigente.
    /// </summary>
    private static void Reserva(ProgramaDeBeca p, OrigenDeReserva origen, decimal monto, decimal desembolsado = 0m, bool vigente = true)
    {
        var r = (ReservaDePresupuesto)Activator.CreateInstance(typeof(ReservaDePresupuesto), nonPublic: true)!;
        void Fijar(string propiedad, object valor) => typeof(ReservaDePresupuesto).GetProperty(propiedad)!.SetValue(r, valor);
        Fijar(nameof(ReservaDePresupuesto.Id), Guid.NewGuid());
        Fijar(nameof(ReservaDePresupuesto.ProgramaId), p.Id);
        Fijar(nameof(ReservaDePresupuesto.Origen), origen);
        Fijar(nameof(ReservaDePresupuesto.OrigenId), Guid.NewGuid());
        Fijar(nameof(ReservaDePresupuesto.PeriodoAcademicoId), Periodo);
        Fijar(nameof(ReservaDePresupuesto.MontoReservado), Dinero.Crear(monto).Valor);
        Fijar(nameof(ReservaDePresupuesto.MontoDesembolsado), Dinero.Crear(desembolsado).Valor);
        Fijar(nameof(ReservaDePresupuesto.OcupaCupo), origen != OrigenDeReserva.Renovacion);
        Fijar(nameof(ReservaDePresupuesto.OperacionId), Guid.NewGuid());
        Fijar(nameof(ReservaDePresupuesto.Estado), vigente ? EstadoDeReserva.Vigente : EstadoDeReserva.Liberada);
        var lista = (List<ReservaDePresupuesto>)typeof(ProgramaDeBeca).GetField("_reservas", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(p)!;
        lista.Add(r);
    }

    [Fact]
    public void CA321_Calculo_ComprometidoYDisponible()
    {
        var p = Vigente(50_000m, cupo: 10);
        Reserva(p, OrigenDeReserva.Oferta, 4_000m);
        Reserva(p, OrigenDeReserva.Beca, 22_000m, desembolsado: 12_000m);    // beca con 10.000 sin desembolsar
        Reserva(p, OrigenDeReserva.Renovacion, 6_000m);

        p.ComprometidoPor(OrigenDeReserva.Oferta).Valor.Should().Be(4_000m);
        p.ComprometidoPor(OrigenDeReserva.Beca).Valor.Should().Be(10_000m);
        p.ComprometidoPor(OrigenDeReserva.Renovacion).Valor.Should().Be(6_000m);
        p.Comprometido.Valor.Should().Be(20_000m);
        p.Desembolsado.Valor.Should().Be(12_000m);
        p.Disponible.Valor.Should().Be(18_000m);
    }

    [Fact]
    public void CA322_Cupo_OfertasYBecasVigentesLoOcupan()
    {
        var p = Vigente(50_000m, cupo: 10);
        for (var i = 0; i < 2; i++) Reserva(p, OrigenDeReserva.Oferta, 100m);
        for (var i = 0; i < 6; i++) Reserva(p, OrigenDeReserva.Beca, 100m);
        Reserva(p, OrigenDeReserva.Beca, 100m, vigente: false);              // beca terminada: no ocupa
        Reserva(p, OrigenDeReserva.Renovacion, 100m);                        // renovación: no ocupa

        p.CupoDisponible.Should().Be(2);
    }

    [Fact]
    public void CA323_RenovacionPendiente_BajaElDisponibleAntesDeAprobarse()
    {
        var p = Vigente(10_000m, cupo: 2);
        var antes = p.Disponible.Valor;

        p.Reservar(new SolicitudDeReserva(OrigenDeReserva.Renovacion, Guid.NewGuid(), Periodo, 3_000m, Guid.NewGuid()), Ahora);

        p.Disponible.Valor.Should().Be(antes - 3_000m);
        p.ComprometidoPor(OrigenDeReserva.Renovacion).Valor.Should().Be(3_000m);
    }

    [Fact]
    public void LoDesembolsadoDeUnaReservaLiberada_SigueContando()
    {
        var p = Vigente(10_000m, cupo: 2);
        Reserva(p, OrigenDeReserva.Beca, 3_000m, desembolsado: 1_000m, vigente: false);

        p.Comprometido.Valor.Should().Be(0m);
        p.Desembolsado.Valor.Should().Be(1_000m);
        p.Disponible.Valor.Should().Be(9_000m);
    }
}

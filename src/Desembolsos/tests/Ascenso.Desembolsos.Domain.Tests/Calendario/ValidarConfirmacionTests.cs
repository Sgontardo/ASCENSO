using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.ConfirmacionDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

/// <summary>
/// HU-43 FA-1/FA-2/FA-3: las validaciones previas al envío del código, sin beca ni OTP (esos van al confirmar).
/// </summary>
public class ValidarConfirmacionTests
{
    private static (CalendarioDeDesembolsos Calendario, DesembolsoId Id) Programado300()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        return (calendario, calendario.Desembolsos[0].Id);
    }

    private static Result Validar(CalendarioDeDesembolsos c, DesembolsoId id, DatosDelPago pago, bool parcial = false) =>
        c.ValidarConfirmacion(id, pago, parcial, CalendarioDePrueba.Ahora);

    [Fact]
    public void Dia_de_pago_se_calcula_en_la_zona_de_la_fundacion()
    {
        var (calendario, id) = Programado300();
        var pago = Pago(300m);
        var medianocheUtc = new DateTimeOffset(pago.FechaDePago.ToDateTime(TimeOnly.MinValue), TimeSpan.Zero);
        var zona = TimeZoneInfo.FindSystemTimeZoneById("America/Caracas");
        calendario.ValidarConfirmacion(id, pago, false, medianocheUtc, zona)
            .Error.Should().Be(CalendarioErrors.FechaDePagoFutura);
        calendario.ValidarConfirmacion(id, pago, false, medianocheUtc.AddHours(4), zona).EsExito.Should().BeTrue();
    }

    [Fact]
    public void Pago_valido_pasa_y_no_cambia_nada()
    {
        var (calendario, id) = Programado300();

        Validar(calendario, id, Pago(300m)).EsExito.Should().BeTrue();

        calendario.Desembolsos.Single().Estado.Should().Be(EstadoDesembolso.Programado);
        calendario.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void FA_2_monto_mayor_al_programado_se_rechaza()
    {
        var (calendario, id) = Programado300();

        Validar(calendario, id, Pago(350m)).Error.Codigo.Should().Be("Desembolso.MontoSuperaLoProgramado");
    }

    [Fact]
    public void FA_2_fecha_futura_se_rechaza()
    {
        var (calendario, id) = Programado300();
        var manana = DateOnly.FromDateTime(CalendarioDePrueba.Ahora.Date).AddDays(1);

        Validar(calendario, id, Pago(fecha: manana)).Error.Codigo.Should().Be("Desembolso.FechaDePagoFutura");
    }

    [Fact]
    public void FA_3_pago_parcial_exige_confirmar_la_diferencia()
    {
        var (calendario, id) = Programado300();

        Validar(calendario, id, Pago(200m)).Error.Codigo.Should().Be("Desembolso.PagoParcialSinConfirmar");
        Validar(calendario, id, Pago(200m), parcial: true).EsExito.Should().BeTrue();
    }

    [Fact]
    public void Desembolso_ya_Pagado_devuelve_YaProcesado()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Pagado));

        Validar(calendario, calendario.Desembolsos[0].Id, Pago()).Error.Codigo
            .Should().Be("Desembolso.YaProcesado");
    }

    [Fact]
    public void Desembolso_de_otro_calendario_no_se_encuentra()
    {
        var (calendario, _) = Programado300();

        Validar(calendario, DesembolsoId.Nuevo(), Pago()).Error.Codigo
            .Should().Be("Calendario.DesembolsoNoEncontrado");
    }

    [Fact]
    public void Pago_parcial_devuelto_sigue_pendiente_de_resolver_y_se_puede_reprogramar()
    {
        var (calendario, id) = Programado300();
        var confirmacion = Confirmar(calendario, id, Pago(200m), confirmaPagoParcial: true);
        confirmacion.EsExito.Should().BeTrue();
        calendario.Desembolsos.Single(d => d.DesembolsoOrigenId == id).EsRemanenteParcial.Should().BeTrue();

        var motivo = MotivoDeDevolucion.Crear("Cuenta rechazada").Valor;
        calendario.RegistrarDevolucion(id, Usd(200m), motivo, "DEV-1", FechaDePago, CalendarioDePrueba.Ahora)
            .EsExito.Should().BeTrue();

        calendario.PendientesDeResolver().Should().ContainSingle(d => d.Id == id);
        var reprogramacion = calendario.Reprogramar(id, FechaDePago.AddDays(5), null, Beca(), CalendarioDePrueba.Ahora);
        reprogramacion.EsExito.Should().BeTrue();
        calendario.PendientesDeResolver().Should().BeEmpty();
    }
}
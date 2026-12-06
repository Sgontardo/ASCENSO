using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.ConfirmacionDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

/// <summary>HU-44: Reprogramar y PendientesDeResolver (CA-44.3 a CA-44.6, FA-3 a FA-5, INV-CAL-01, 08, 09 y 13).</summary>
public class ReprogramarDesembolsoTests
{
    private static readonly DateOnly NuevaFecha = new(2026, 12, 15);
    private static readonly DateOnly FechaEvento = new(2026, 3, 5);

    private static (CalendarioDeDesembolsos Calendario, DesembolsoId Id) Devuelto300()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var id = calendario.Desembolsos[0].Id;
        Confirmar(calendario, id, Pago(300m));
        calendario.RegistrarDevolucion(
            id, Usd(300m), MotivoDeDevolucion.Crear("Cuenta inexistente").Valor,
            "DEV-001", FechaEvento, CalendarioDePrueba.Ahora);
        calendario.ExtraerEventos();
        return (calendario, id);
    }

    private static (CalendarioDeDesembolsos Calendario, DesembolsoId Id) Fallido300()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var id = calendario.Desembolsos[0].Id;
        calendario.RegistrarFalla(
            id, MotivoDeFalla.Crear("Rechazo bancario").Valor, FechaEvento, CalendarioDePrueba.Ahora);
        calendario.ExtraerEventos();
        return (calendario, id);
    }

    [Theory]
    [InlineData(EstadoDeBecaParaCalendario.Activa)]
    [InlineData(EstadoDeBecaParaCalendario.Renovada)]
    public void CA_44_3_reprogramar_Devuelto_crea_Programado_de_300_con_origen_conserva_Devuelto_y_registra_evento(
        EstadoDeBecaParaCalendario estadoBeca)
    {
        var (calendario, origenId) = Devuelto300();

        var resultado = calendario.Reprogramar(
            origenId, NuevaFecha, null, Beca(estadoBeca), CalendarioDePrueba.Ahora);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.FueCancelado.Should().BeFalse();
        calendario.Desembolsos.Should().HaveCount(2);

        var original = calendario.Desembolsos.Single(d => d.Id == origenId);
        original.Estado.Should().Be(EstadoDesembolso.Devuelto);

        var nuevo = resultado.Valor.Nuevo!;
        nuevo.Id.Should().NotBe(origenId);
        nuevo.Estado.Should().Be(EstadoDesembolso.Programado);
        nuevo.Monto.Should().Be(Usd(300m));
        nuevo.FechaProgramada.Should().Be(NuevaFecha);
        nuevo.DesembolsoOrigenId.Should().Be(origenId);
        nuevo.Destinatario.Should().Be(original.Destinatario);

        var evento = calendario.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<DesembolsoReprogramado>().Subject;
        evento.BecaId.Should().Be(CalendarioDePrueba.Beca);
        evento.BecarioId.Should().Be(DatosDePrueba.Becario);
        evento.DesembolsoId.Should().Be(nuevo.Id);
        evento.DesembolsoOrigenId.Should().Be(origenId);
        evento.Monto.Should().Be(300m);
        evento.Moneda.Should().Be("USD");
        evento.FechaProgramada.Should().Be(NuevaFecha);
        evento.Estado.Should().Be("Programado");
        evento.OcurridoEn.Should().Be(CalendarioDePrueba.Ahora);
    }

    [Fact]
    public void Reprogramar_Fallido_permite_cambiar_destinatario_y_crea_Programado_con_origen()
    {
        var (calendario, origenId) = Fallido300();
        var universidad = Destinatario.ParaUniversidad(DatosDePrueba.Universidad);

        var resultado = calendario.Reprogramar(
            origenId, NuevaFecha, universidad, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora);

        resultado.EsExito.Should().BeTrue();
        calendario.Desembolsos.Single(d => d.Id == origenId).Estado.Should().Be(EstadoDesembolso.Fallido);
        var nuevo = resultado.Valor.Nuevo!;
        nuevo.Estado.Should().Be(EstadoDesembolso.Programado);
        nuevo.Monto.Should().Be(Usd(300m));
        nuevo.Destinatario.Should().Be(universidad);
        nuevo.DesembolsoOrigenId.Should().Be(origenId);
    }

    [Fact]
    public void Reprogramar_devolucion_parcial_crea_el_nuevo_por_lo_devuelto_y_respeta_el_remanente_en_el_tope()
    {
        // Tope aprobado 1.200: 1 cuota pagada de 300 (devuelto 100 -> remanente 200) + 3 cuotas Programadas de 300 (900) = 1.100 comprometidos.
        var calendario = CalendarioDePrueba.Rehidratado(
            (300m, EstadoDesembolso.Programado),
            (300m, EstadoDesembolso.Programado),
            (300m, EstadoDesembolso.Programado),
            (300m, EstadoDesembolso.Programado));
        var primeroId = calendario.Desembolsos[0].Id;
        Confirmar(calendario, primeroId, Pago(300m));
        calendario.RegistrarDevolucion(
            primeroId, Usd(100m), MotivoDeDevolucion.Crear("Devolución parcial").Valor,
            "DEV-PAR-100", FechaEvento, CalendarioDePrueba.Ahora);
        calendario.ExtraerEventos();

        calendario.PendientesDeResolver().Should().ContainSingle()
            .Which.MontoPendienteDeResolver().Should().Be(Usd(100m));

        var resultado = calendario.Reprogramar(
            primeroId, NuevaFecha, null, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Nuevo!.Monto.Should().Be(Usd(100m));
        calendario.Desembolsado().Should().Be(Usd(200m));
        calendario.PendientesDeResolver().Should().BeEmpty();
    }

    [Theory]
    [InlineData(EstadoDesembolso.Fallido)]
    [InlineData(EstadoDesembolso.Devuelto)]
    public void CA_44_4_Fallido_y_Devuelto_nunca_vuelven_a_Programado_ni_pasan_a_Pagado(EstadoDesembolso estado)
    {
        estado.PuedePasarA(EstadoDesembolso.Programado).Should().BeFalse();
        estado.PuedePasarA(EstadoDesembolso.Pagado).Should().BeFalse();
        estado.PuedePasarA(EstadoDesembolso.Cancelado).Should().BeTrue();

        var (calendario, id) = estado == EstadoDesembolso.Fallido ? Fallido300() : Devuelto300();

        Confirmar(calendario, id, Pago(300m)).EsFallo.Should().BeTrue();
        calendario.ValidarConfirmacion(id, Pago(300m), false, CalendarioDePrueba.Ahora).EsFallo.Should().BeTrue();
        calendario.Desembolsos.Single().Estado.Should().Be(estado);

        calendario.Reprogramar(
                id, NuevaFecha, null, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora)
            .EsExito.Should().BeTrue();
        calendario.Desembolsos.Single(d => d.Id == id).Estado.Should().Be(estado);
    }

    [Fact]
    public void FA_3_reprogramar_con_beca_Suspendida_deja_el_nuevo_desembolso_Detenido()
    {
        var (calendario, origenId) = Devuelto300();

        var resultado = calendario.Reprogramar(
            origenId, NuevaFecha, null, Beca(EstadoDeBecaParaCalendario.Suspendida), CalendarioDePrueba.Ahora);

        resultado.EsExito.Should().BeTrue();
        var nuevo = resultado.Valor.Nuevo!;
        nuevo.Estado.Should().Be(EstadoDesembolso.Detenido);
        nuevo.Monto.Should().Be(Usd(300m));
        nuevo.DesembolsoOrigenId.Should().Be(origenId);
        calendario.Desembolsos.Single(d => d.Id == origenId).Estado.Should().Be(EstadoDesembolso.Devuelto);
        calendario.PendientesDeResolver().Should().BeEmpty();

        calendario.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<DesembolsoReprogramado>()
            .Which.Estado.Should().Be("Detenido");
    }

    [Theory]
    [InlineData(EstadoDeBecaParaCalendario.Revocada, "Revocacion")]
    [InlineData(EstadoDeBecaParaCalendario.Concluida, "Conclusion")]
    public void CA_44_5_beca_Revocada_o_Concluida_no_reprograma_cancela_el_pendiente_y_publica_DesembolsoCancelado(
        EstadoDeBecaParaCalendario estadoBeca, string causaEsperada)
    {
        var (calendario, origenId) = Devuelto300();

        var resultado = calendario.Reprogramar(
            origenId, default, null, Beca(estadoBeca), CalendarioDePrueba.Ahora);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.FueCancelado.Should().BeTrue();
        resultado.Valor.Nuevo.Should().BeNull();
        calendario.Desembolsos.Should().ContainSingle();

        var cancelado = calendario.Desembolsos.Single();
        cancelado.Estado.Should().Be(EstadoDesembolso.Cancelado);
        cancelado.CausaDeCancelacion.Should().NotBeNull();
        cancelado.CanceladoEn.Should().Be(CalendarioDePrueba.Ahora);
        calendario.PendientesDeResolver().Should().BeEmpty();

        var evento = calendario.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<DesembolsoCancelado>().Subject;
        evento.BecaId.Should().Be(CalendarioDePrueba.Beca);
        evento.BecarioId.Should().Be(DatosDePrueba.Becario);
        evento.DesembolsoId.Should().Be(origenId);
        evento.Monto.Should().Be(300m);
        evento.Moneda.Should().Be("USD");
        evento.Causa.Should().Be(causaEsperada);
        evento.OcurridoEn.Should().Be(CalendarioDePrueba.Ahora);
    }

    [Fact]
    public void Cancelar_por_beca_Revocada_una_devolucion_parcial_cancela_solo_lo_devuelto_y_conserva_lo_pagado()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var id = calendario.Desembolsos[0].Id;
        Confirmar(calendario, id, Pago(300m));
        calendario.RegistrarDevolucion(
            id, Usd(100m), MotivoDeDevolucion.Crear("Cuenta cerrada").Valor,
            "DEV-PAR-REV", FechaEvento, CalendarioDePrueba.Ahora);
        calendario.ExtraerEventos();

        var resultado = calendario.Reprogramar(
            id, default, null, Beca(EstadoDeBecaParaCalendario.Revocada), CalendarioDePrueba.Ahora);

        resultado.EsExito.Should().BeTrue();
        calendario.Desembolsado().Should().Be(Usd(200m));
        calendario.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<DesembolsoCancelado>()
            .Which.Monto.Should().Be(100m);
    }

    [Fact]
    public void Reprogramacion_que_supera_el_tope_del_periodo_se_rechaza_e_informa_el_maximo_disponible()
    {
        // Tope 1.200: 1.000 ya Programados + un Devuelto de 300 -> máximo disponible 200.
        var calendario = CalendarioDePrueba.Rehidratado(
            (1000m, EstadoDesembolso.Programado),
            (300m, EstadoDesembolso.Devuelto));
        var devueltoId = calendario.Desembolsos[1].Id;

        var resultado = calendario.Reprogramar(
            devueltoId, NuevaFecha, null, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Calendario.TopeExcedido");
        resultado.Error.Mensaje.Should().Contain("200.00");
        calendario.Desembolsos.Should().HaveCount(2);
        calendario.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void Bandeja_PendientesDeResolver_y_CA_44_6_excluyen_los_resueltos_y_no_cuentan_como_pagados()
    {
        var calendario = CalendarioDePrueba.Rehidratado(
            (300m, EstadoDesembolso.Programado),
            (300m, EstadoDesembolso.Programado),
            (300m, EstadoDesembolso.Programado));
        var fallidoId = calendario.Desembolsos[0].Id;
        var devueltoSinResolverId = calendario.Desembolsos[1].Id;
        var devueltoReprogramadoId = calendario.Desembolsos[2].Id;

        calendario.RegistrarFalla(
            fallidoId, MotivoDeFalla.Crear("Sin fondos").Valor, FechaEvento, CalendarioDePrueba.Ahora);

        Confirmar(calendario, devueltoSinResolverId, Pago(300m, referencia: "REF-A"));
        calendario.RegistrarDevolucion(
            devueltoSinResolverId, Usd(300m), MotivoDeDevolucion.Crear("Cuenta errónea").Valor,
            "DEV-A", FechaEvento, CalendarioDePrueba.Ahora);

        Confirmar(calendario, devueltoReprogramadoId, Pago(300m, referencia: "REF-B"));
        calendario.RegistrarDevolucion(
            devueltoReprogramadoId, Usd(300m), MotivoDeDevolucion.Crear("Titular distinto").Valor,
            "DEV-B", FechaEvento, CalendarioDePrueba.Ahora);
        calendario.Reprogramar(
            devueltoReprogramadoId, NuevaFecha, null, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora);

        calendario.PendientesDeResolver().Select(d => d.Id)
            .Should().BeEquivalentTo(new[] { fallidoId, devueltoSinResolverId });

        // CA-44.6: ni el Fallido ni los Devueltos totales suman en desembolsado.
        calendario.Desembolsado().Should().Be(Dinero.Cero("USD"));
    }

    [Fact]
    public void Reprogramar_valida_estado_origen_doble_resolucion_beca_fecha_y_existencia()
    {
        var (calendario, id) = Devuelto300();

        calendario.Reprogramar(
                DesembolsoId.Nuevo(), NuevaFecha, null, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Calendario.DesembolsoNoEncontrado");

        calendario.Reprogramar(
                id, NuevaFecha, null, new EstadoBecaParaPagos(BecaId.Nuevo(), EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Calendario.BecaInconsistente");

        calendario.Reprogramar(
                id, default, null, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Desembolso.FechaObligatoria");

        calendario.Reprogramar(
                id, NuevaFecha, null, Beca(EstadoDeBecaParaCalendario.Otorgada), CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Calendario.BecaNoActiva");

        // Primera reprogramación resuelve el Devuelto; una segunda se rechaza con YaResuelto.
        calendario.Reprogramar(
            id, NuevaFecha, null, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora)
            .EsExito.Should().BeTrue();
        var nuevoProgramadoId = calendario.Desembolsos.Last().Id;

        calendario.Reprogramar(
                id, NuevaFecha, null, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Desembolso.YaResuelto");

        // Un Programado no es Fallido ni Devuelto -> TransicionNoPermitida.
        calendario.Reprogramar(
                nuevoProgramadoId, NuevaFecha, null, Beca(EstadoDeBecaParaCalendario.Activa), CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Desembolso.TransicionNoPermitida");
    }
}

using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using static Ascenso.Desembolsos.Domain.Tests.Calendario.ConfirmacionDePrueba;

namespace Ascenso.Desembolsos.Domain.Tests.Calendario;

/// <summary>HU-44: RegistrarFalla y RegistrarDevolucion (CA-44.1, CA-44.2, FA-1, FA-2, INV-CAL-07, INV-CAL-13).</summary>
public class RegistrarFallaYDevolucionTests
{
    private static readonly DateOnly FechaFalla = new(2026, 3, 2);
    private static readonly DateOnly FechaDevolucion = new(2026, 3, 5);

    private static (CalendarioDeDesembolsos Calendario, DesembolsoId Id) Pagado300()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var id = calendario.Desembolsos[0].Id;
        Confirmar(calendario, id, Pago(300m));
        calendario.ExtraerEventos();
        return (calendario, id);
    }

    [Fact]
    public void CA_44_2_marca_Fallido_un_Programado_no_cambia_desembolsado_y_registra_DesembolsoFallido()
    {
        var calendario = CalendarioDePrueba.Rehidratado(
            (300m, EstadoDesembolso.Pagado),
            (300m, EstadoDesembolso.Programado));
        var programadoId = calendario.Desembolsos[1].Id;
        var desembolsadoAntes = calendario.Desembolsado();
        var motivo = MotivoDeFalla.Crear("Transferencia rechazada por el banco").Valor;

        var resultado = calendario.RegistrarFalla(programadoId, motivo, FechaFalla, CalendarioDePrueba.Ahora);

        resultado.EsExito.Should().BeTrue();
        var fallido = calendario.Desembolsos[1];
        fallido.Estado.Should().Be(EstadoDesembolso.Fallido);
        fallido.Falla.Should().NotBeNull();
        fallido.Falla!.Fecha.Should().Be(FechaFalla);
        fallido.Falla.Motivo.Valor.Should().Be("Transferencia rechazada por el banco");
        fallido.Falla.RegistradaEn.Should().Be(CalendarioDePrueba.Ahora);
        resultado.Valor.Id.Should().Be(programadoId);

        calendario.Desembolsado().Should().Be(desembolsadoAntes).And.Be(Usd(300m));

        var evento = calendario.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<DesembolsoFallido>().Subject;
        evento.BecaId.Should().Be(CalendarioDePrueba.Beca);
        evento.BecarioId.Should().Be(DatosDePrueba.Becario);
        evento.DesembolsoId.Should().Be(programadoId);
        evento.Monto.Should().Be(300m);
        evento.Moneda.Should().Be("USD");
        evento.Fecha.Should().Be(FechaFalla);
        evento.Motivo.Should().Be("Transferencia rechazada por el banco");
        evento.AccionEsperada.Should().NotBeNullOrWhiteSpace();
        evento.OcurridoEn.Should().Be(CalendarioDePrueba.Ahora);
    }

    [Theory]
    [InlineData(EstadoDesembolso.Pagado)]
    [InlineData(EstadoDesembolso.Fallido)]
    [InlineData(EstadoDesembolso.Devuelto)]
    [InlineData(EstadoDesembolso.Detenido)]
    [InlineData(EstadoDesembolso.Cancelado)]
    public void RegistrarFalla_desde_estado_distinto_de_Programado_se_rechaza_sin_cambios(EstadoDesembolso estado)
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, estado));
        var id = calendario.Desembolsos[0].Id;
        var motivo = MotivoDeFalla.Crear("Cuenta bloqueada").Valor;

        var resultado = calendario.RegistrarFalla(id, motivo, FechaFalla, CalendarioDePrueba.Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Desembolso.TransicionNoPermitida");
        calendario.Desembolsos[0].Estado.Should().Be(estado);
        calendario.Desembolsos[0].Falla.Should().BeNull();
        calendario.EventosPendientes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void MotivoDeFalla_vacio_se_rechaza_con_MotivoObligatorio(string? texto)
    {
        var resultado = MotivoDeFalla.Crear(texto);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Desembolso.MotivoObligatorio");
    }

    [Fact]
    public void RegistrarFalla_sin_motivo_o_sin_fecha_se_rechaza_sin_cambios()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var id = calendario.Desembolsos[0].Id;
        var motivo = MotivoDeFalla.Crear("Error de red").Valor;

        calendario.RegistrarFalla(id, null, FechaFalla, CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Desembolso.MotivoObligatorio");
        calendario.RegistrarFalla(id, motivo, default, CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Desembolso.FechaObligatoria");

        calendario.Desembolsos[0].Estado.Should().Be(EstadoDesembolso.Programado);
        calendario.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RegistrarFalla_de_desembolso_inexistente_falla()
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, EstadoDesembolso.Programado));
        var motivo = MotivoDeFalla.Crear("Error bancario").Valor;

        var resultado = calendario.RegistrarFalla(DesembolsoId.Nuevo(), motivo, FechaFalla, CalendarioDePrueba.Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Calendario.DesembolsoNoEncontrado");
        calendario.EventosPendientes.Should().BeEmpty();
    }

    // ── RegistrarDevolucion (Tarea 1.2) ──────────────────────────────────────

    [Fact]
    public void CA_44_1_registra_devolucion_marca_Devuelto_baja_desembolsado_y_publica_DesembolsoDevuelto()
    {
        var (calendario, id) = Pagado300();
        var motivo = MotivoDeDevolucion.Crear("Cuenta inexistente").Valor;

        var resultado = calendario.RegistrarDevolucion(
            id, Usd(300m), motivo, "DEV-9001", FechaDevolucion, CalendarioDePrueba.Ahora);

        resultado.EsExito.Should().BeTrue();
        var devuelto = calendario.Desembolsos.Single();
        devuelto.Estado.Should().Be(EstadoDesembolso.Devuelto);
        devuelto.Devolucion.Should().NotBeNull();
        devuelto.Devolucion!.Fecha.Should().Be(FechaDevolucion);
        devuelto.Devolucion.MontoDevuelto.Should().Be(Usd(300m));
        devuelto.Devolucion.Motivo.Valor.Should().Be("Cuenta inexistente");
        devuelto.Devolucion.Referencia.Should().Be("DEV-9001");
        devuelto.Devolucion.RegistradaEn.Should().Be(CalendarioDePrueba.Ahora);
        resultado.Valor.Id.Should().Be(id);

        calendario.Desembolsado().Should().Be(Dinero.Cero("USD"));

        var evento = calendario.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<DesembolsoDevuelto>().Subject;
        evento.BecaId.Should().Be(CalendarioDePrueba.Beca);
        evento.BecarioId.Should().Be(DatosDePrueba.Becario);
        evento.DesembolsoId.Should().Be(id);
        evento.MontoDevuelto.Should().Be(300m);
        evento.Moneda.Should().Be("USD");
        evento.Fecha.Should().Be(FechaDevolucion);
        evento.Motivo.Should().Be("Cuenta inexistente");
        evento.Referencia.Should().Be("DEV-9001");
        evento.AccionEsperada.Should().Be(AccionesDeNotificacion.VerificarDatosDePago);
        evento.OcurridoEn.Should().Be(CalendarioDePrueba.Ahora);
    }

    [Fact]
    public void Devolucion_parcial_conserva_el_remanente_como_pagado_y_publica_solo_el_monto_devuelto()
    {
        var (calendario, id) = Pagado300();
        var motivo = MotivoDeDevolucion.Crear("Reverso parcial del banco").Valor;

        var resultado = calendario.RegistrarDevolucion(
            id, Usd(100m), motivo, "DEV-PAR-01", FechaDevolucion, CalendarioDePrueba.Ahora);

        resultado.EsExito.Should().BeTrue();
        var devuelto = calendario.Desembolsos.Single();
        devuelto.Estado.Should().Be(EstadoDesembolso.Devuelto);
        devuelto.MontoEfectivamentePagado().Should().Be(Usd(200m));
        calendario.Desembolsado().Should().Be(Usd(200m));

        calendario.EventosPendientes.OfType<DesembolsoDevuelto>()
            .Should().ContainSingle().Which.MontoDevuelto.Should().Be(100m);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void FA_2_devolucion_sin_motivo_se_rechaza_y_no_registra_nada(string? texto)
    {
        var creacion = MotivoDeDevolucion.Crear(texto);
        creacion.EsFallo.Should().BeTrue();
        creacion.Error.Codigo.Should().Be("Desembolso.MotivoObligatorio");

        var (calendario, id) = Pagado300();
        var resultado = calendario.RegistrarDevolucion(
            id, Usd(300m), null, "DEV-9001", FechaDevolucion, CalendarioDePrueba.Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Desembolso.MotivoObligatorio");
        calendario.Desembolsos.Single().Estado.Should().Be(EstadoDesembolso.Pagado);
        calendario.Desembolsos.Single().Devolucion.Should().BeNull();
        calendario.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void Monto_devuelto_mayor_al_pagado_se_rechaza_sin_cambios()
    {
        var (calendario, id) = Pagado300();
        var motivo = MotivoDeDevolucion.Crear("Titular distinto").Valor;

        var resultado = calendario.RegistrarDevolucion(
            id, Usd(350m), motivo, "DEV-9002", FechaDevolucion, CalendarioDePrueba.Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Desembolso.DevolucionSuperaLoPagado");
        calendario.Desembolsos.Single().Estado.Should().Be(EstadoDesembolso.Pagado);
        calendario.Desembolsos.Single().Devolucion.Should().BeNull();
        calendario.Desembolsado().Should().Be(Usd(300m));
        calendario.EventosPendientes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(EstadoDesembolso.Programado)]
    [InlineData(EstadoDesembolso.Fallido)]
    [InlineData(EstadoDesembolso.Devuelto)]
    [InlineData(EstadoDesembolso.Detenido)]
    [InlineData(EstadoDesembolso.Cancelado)]
    public void RegistrarDevolucion_desde_estado_distinto_de_Pagado_se_rechaza_sin_cambios(EstadoDesembolso estado)
    {
        var calendario = CalendarioDePrueba.Rehidratado((300m, estado));
        var id = calendario.Desembolsos[0].Id;
        var motivo = MotivoDeDevolucion.Crear("Cuenta cerrada").Valor;

        var resultado = calendario.RegistrarDevolucion(
            id, Usd(300m), motivo, "DEV-9003", FechaDevolucion, CalendarioDePrueba.Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Desembolso.TransicionNoPermitida");
        calendario.Desembolsos[0].Estado.Should().Be(estado);
        calendario.Desembolsos[0].Devolucion.Should().BeNull();
        calendario.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RegistrarDevolucion_valida_referencia_monto_positivo_moneda_fecha_y_existencia()
    {
        var (calendario, id) = Pagado300();
        var motivo = MotivoDeDevolucion.Crear("Cuenta cerrada").Valor;

        calendario.RegistrarDevolucion(id, Usd(300m), motivo, "  ", FechaDevolucion, CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Desembolso.ReferenciaObligatoria");
        calendario.RegistrarDevolucion(id, Dinero.Cero("USD"), motivo, "DEV-1", FechaDevolucion, CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Desembolso.MontoDeDevolucionNoPositivo");
        calendario.RegistrarDevolucion(
                id, Dinero.Crear(100m, "EUR").Valor, motivo, "DEV-1", FechaDevolucion, CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Calendario.MonedaDistinta");
        calendario.RegistrarDevolucion(id, Usd(300m), motivo, "DEV-1", default, CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Desembolso.FechaObligatoria");
        calendario.RegistrarDevolucion(
                DesembolsoId.Nuevo(), Usd(300m), motivo, "DEV-1", FechaDevolucion, CalendarioDePrueba.Ahora)
            .Error.Codigo.Should().Be("Calendario.DesembolsoNoEncontrado");

        calendario.Desembolsos.Single().Estado.Should().Be(EstadoDesembolso.Pagado);
        calendario.EventosPendientes.Should().BeEmpty();
    }
}

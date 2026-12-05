using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Calendario;

public class AgregarDesembolsoAlCalendarioHandlerTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static AgregarDesembolsoAlCalendario Comando(
        EscenarioDeProgramacion e, decimal monto,
        TipoDeDestinatario destinatario = TipoDeDestinatario.Becario) =>
        new(e.Beca.BecaId.Valor, new DesembolsoSolicitado(monto, new DateOnly(2026, 6, 1), destinatario));

    [Fact]
    public async Task Agregar_300_a_900_queda_Programado_y_se_actualiza_el_calendario()
    {
        var e = new EscenarioDeProgramacion();
        var calendario = e.CalendarioExistenteCon900();

        var r = await e.HandlerDeAgregar().Handle(Comando(e, 300m), Ct);

        r.EsExito.Should().BeTrue();
        r.Valor.Desembolsos.Should().HaveCount(4);
        r.Valor.Desembolsos.Last().Estado.Should().Be("Programado");
        await e.Calendarios.Received(1).ActualizarAsync(calendario, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA_42_6_Agregar_400_a_900_se_rechaza_e_informa_el_maximo_300()
    {
        var e = new EscenarioDeProgramacion();
        e.CalendarioExistenteCon900();

        var r = await e.HandlerDeAgregar().Handle(Comando(e, 400m), Ct);

        r.Error.Codigo.Should().Be("Calendario.TopeExcedido");
        r.Error.Mensaje.Should().Contain("300.00");
        await e.Calendarios.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
    }

    [Fact]
    public async Task Sin_calendario_previo_es_NoEncontrado()
    {
        var e = new EscenarioDeProgramacion();
        e.Calendarios.ObtenerParaActualizarAsync(Arg.Any<BecaId>(), Arg.Any<PeriodoAcademico>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CalendarioDeDesembolsos?>(null));

        var r = await e.HandlerDeAgregar().Handle(Comando(e, 100m), Ct);

        r.Error.Codigo.Should().Be("General.NoEncontrado");
    }

    [Fact]
    public async Task Pago_al_becario_sin_datos_de_pago_se_rechaza_y_se_pide_el_aviso()
    {
        var e = new EscenarioDeProgramacion();
        e.CalendarioExistenteCon900();
        e.SinDatosDePago();

        var r = await e.HandlerDeAgregar().Handle(Comando(e, 100m), Ct);

        r.Error.Codigo.Should().Be("Calendario.SinDatosDePago");
        await e.Avisos.Received(1).SolicitarRegistroDeDatosDePagoAsync(
            e.Beca.BecaId, e.Beca.BecarioId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Pago_a_la_universidad_no_necesita_datos_de_pago()
    {
        var e = new EscenarioDeProgramacion();
        e.CalendarioExistenteCon900();
        e.SinDatosDePago();

        var r = await e.HandlerDeAgregar().Handle(Comando(e, 100m, TipoDeDestinatario.UniversidadAliada), Ct);

        r.EsExito.Should().BeTrue();
        await e.Avisos.DidNotReceiveWithAnyArgs().SolicitarRegistroDeDatosDePagoAsync(default, default, default);
    }

    [Fact]
    public async Task Beca_suspendida_se_rechaza()
    {
        var e = new EscenarioDeProgramacion();
        e.CalendarioExistenteCon900();
        e.UsarBeca(e.Beca with { Estado = EstadoDeLaBeca.Suspendida });

        var r = await e.HandlerDeAgregar().Handle(Comando(e, 100m), Ct);

        r.Error.Codigo.Should().Be("Calendario.BecaNoActiva");
    }

    [Fact]
    public async Task Monto_cero_se_rechaza()
    {
        var e = new EscenarioDeProgramacion();
        e.CalendarioExistenteCon900();

        var r = await e.HandlerDeAgregar().Handle(Comando(e, 0m), Ct);

        r.Error.Codigo.Should().Be("Calendario.MontoNoPositivo");
    }

    [Fact]
    public async Task Sin_el_rol_de_administrador_financiero_se_niega_el_acceso()
    {
        var e = new EscenarioDeProgramacion();
        e.CalendarioExistenteCon900();
        e.Usuario.TieneRol(Arg.Any<string>()).Returns(false);

        var r = await e.HandlerDeAgregar().Handle(Comando(e, 100m), Ct);

        r.Error.Should().Be(Error.AccesoDenegado);
    }
}

using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Calendario;

public class ProgramarCalendarioHandlerTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static ProgramarCalendario Comando(
        EscenarioDeProgramacion e,
        IReadOnlyList<DesembolsoSolicitado>? desembolsos = null,
        ModalidadDePago modalidad = ModalidadDePago.Mensual) =>
        new(e.Beca.BecaId.Valor, modalidad, desembolsos ?? EscenarioDeProgramacion.CuatroDe300());

    [Fact]
    public async Task CA_42_1_Calendario_valido_se_guarda_y_devuelve_los_4_desembolsos()
    {
        var e = new EscenarioDeProgramacion();

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.EsExito.Should().BeTrue();
        r.Valor.Periodo.Should().Be("2026-1");
        r.Valor.Modalidad.Should().Be("Mensual");
        r.Valor.Desembolsos.Should().HaveCount(4);
        r.Valor.Desembolsos.Should().OnlyContain(d => d.Estado == "Programado" && d.Monto == 300m);
        await e.Calendarios.Received(1).AgregarAsync(
            Arg.Is<CalendarioDeDesembolsos>(c => c.Desembolsos.Count == 4), Arg.Any<CancellationToken>());
        await e.Avisos.DidNotReceiveWithAnyArgs().SolicitarRegistroDeDatosDePagoAsync(default, default, default);
    }

    [Fact]
    public async Task El_destinatario_sale_de_la_beca_y_no_del_body()
    {
        var e = new EscenarioDeProgramacion();

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.Valor.Desembolsos.Should().OnlyContain(
            d => d.DestinatarioTipo == "Becario" && d.DestinatarioId == e.Beca.BecarioId.Valor);
    }

    [Fact]
    public async Task CA_42_3_Un_calendario_que_supera_el_tope_se_rechaza_con_el_maximo_y_no_se_guarda()
    {
        var e = new EscenarioDeProgramacion();
        var desembolsos = new[]
        {
            new DesembolsoSolicitado(650m, new DateOnly(2026, 3, 1), TipoDeDestinatario.Becario),
            new DesembolsoSolicitado(650m, new DateOnly(2026, 4, 1), TipoDeDestinatario.Becario)
        };

        var r = await e.HandlerDeProgramar().Handle(Comando(e, desembolsos), Ct);

        r.Error.Codigo.Should().Be("Calendario.TopeExcedido");
        r.Error.Mensaje.Should().Contain("1200.00");
        await e.Calendarios.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task FA_3_Sin_datos_de_pago_se_rechaza_y_se_pide_el_aviso_al_becario()
    {
        var e = new EscenarioDeProgramacion();
        e.SinDatosDePago();

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.Error.Codigo.Should().Be("Calendario.SinDatosDePago");
        await e.Avisos.Received(1).SolicitarRegistroDeDatosDePagoAsync(
            e.Beca.BecaId, e.Beca.BecarioId, Arg.Any<CancellationToken>());
        await e.Calendarios.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Pago_directo_a_la_universidad_no_necesita_datos_de_pago_ni_envia_aviso()
    {
        var e = new EscenarioDeProgramacion();
        e.SinDatosDePago();
        var desembolsos = new[]
        {
            new DesembolsoSolicitado(1200m, new DateOnly(2026, 3, 1), TipoDeDestinatario.UniversidadAliada)
        };

        var r = await e.HandlerDeProgramar().Handle(
            Comando(e, desembolsos, ModalidadDePago.PagoDirectoALaUniversidad), Ct);

        r.EsExito.Should().BeTrue();
        r.Valor.Desembolsos.Single().DestinatarioTipo.Should().Be("UniversidadAliada");
        r.Valor.Desembolsos.Single().DestinatarioId.Should().Be(e.Beca.UniversidadId!.Value.Valor);
        await e.Avisos.DidNotReceiveWithAnyArgs().SolicitarRegistroDeDatosDePagoAsync(default, default, default);
    }

    [Fact]
    public async Task Pago_a_la_universidad_en_una_beca_sin_universidad_aliada_falla()
    {
        var e = new EscenarioDeProgramacion();
        e.UsarBeca(e.Beca with { UniversidadId = null });
        var desembolsos = new[]
        {
            new DesembolsoSolicitado(1200m, new DateOnly(2026, 3, 1), TipoDeDestinatario.UniversidadAliada)
        };

        var r = await e.HandlerDeProgramar().Handle(Comando(e, desembolsos), Ct);

        r.Error.Codigo.Should().Be("Planificacion.SinUniversidadAliada");
    }

    [Fact]
    public async Task CA_42_5_Beca_suspendida_se_rechaza_sin_aviso()
    {
        var e = new EscenarioDeProgramacion();
        e.UsarBeca(e.Beca with { Estado = EstadoDeLaBeca.Suspendida });

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.Error.Codigo.Should().Be("Calendario.BecaNoActiva");
        await e.Avisos.DidNotReceiveWithAnyArgs().SolicitarRegistroDeDatosDePagoAsync(default, default, default);
    }

    [Fact]
    public async Task CA_42_4_Compromiso_exigido_y_no_aprobado_se_rechaza()
    {
        var e = new EscenarioDeProgramacion();
        e.UsarBeca(e.Beca with { CompromisoExigido = true, CompromisoAprobado = false });

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.Error.Codigo.Should().Be("Calendario.CompromisoNoAprobado");
    }

    [Fact]
    public async Task Si_la_replica_no_tiene_la_beca_se_usa_el_respaldo()
    {
        var e = new EscenarioDeProgramacion();
        var beca = e.Beca;
        e.SinBecaEnLaReplica();
        e.Respaldo.ObtenerAsync(Arg.Any<BecaId>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<BecaParaPagos?>(beca));

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task Beca_que_no_existe_en_ninguna_fuente_es_NoEncontrado()
    {
        var e = new EscenarioDeProgramacion();
        e.SinBecaEnLaReplica();

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.Error.Codigo.Should().Be("General.NoEncontrado");
    }

    [Fact]
    public async Task Periodo_inexistente_en_el_calendario_academico_es_NoEncontrado()
    {
        var e = new EscenarioDeProgramacion();
        e.Periodos.ObtenerAsync(Arg.Any<PeriodoAcademico>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PeriodoDelCalendario?>(null));

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.Error.Codigo.Should().Be("General.NoEncontrado");
    }

    [Fact]
    public async Task Si_la_beca_ya_tiene_calendario_en_el_periodo_se_rechaza()
    {
        var e = new EscenarioDeProgramacion();
        e.Calendarios.ExisteAsync(Arg.Any<BecaId>(), Arg.Any<PeriodoAcademico>(), Arg.Any<CancellationToken>())
            .Returns(true);

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.Error.Codigo.Should().Be("Calendario.YaProgramado");
        await e.Calendarios.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Monto_negativo_se_rechaza_como_monto_no_positivo()
    {
        var e = new EscenarioDeProgramacion();
        var desembolsos = new[] { new DesembolsoSolicitado(-5m, new DateOnly(2026, 3, 1), TipoDeDestinatario.Becario) };

        var r = await e.HandlerDeProgramar().Handle(Comando(e, desembolsos), Ct);

        r.Error.Codigo.Should().Be("Calendario.MontoNoPositivo");
    }

    [Fact]
    public async Task Sin_desembolsos_se_rechaza()
    {
        var e = new EscenarioDeProgramacion();

        var r = await e.HandlerDeProgramar().Handle(
            Comando(e, Array.Empty<DesembolsoSolicitado>()), Ct);

        r.Error.Codigo.Should().Be("Calendario.SinDesembolsos");
    }

    [Fact]
    public async Task Beca_con_id_vacio_es_error_de_validacion()
    {
        var e = new EscenarioDeProgramacion();

        var r = await e.HandlerDeProgramar().Handle(
            new ProgramarCalendario(Guid.Empty, ModalidadDePago.Mensual, EscenarioDeProgramacion.CuatroDe300()), Ct);

        r.Error.Codigo.Should().Be("Validacion.Datos");
    }

    [Fact]
    public async Task Modalidad_inexistente_es_error_de_validacion()
    {
        var e = new EscenarioDeProgramacion();

        var r = await e.HandlerDeProgramar().Handle(
            new ProgramarCalendario(e.Beca.BecaId.Valor, (ModalidadDePago)99, EscenarioDeProgramacion.CuatroDe300()), Ct);

        r.Error.Codigo.Should().Be("Validacion.Datos");
    }

    [Fact]
    public async Task Sin_el_rol_de_administrador_financiero_se_niega_el_acceso()
    {
        var e = new EscenarioDeProgramacion();
        e.Usuario.TieneRol(Arg.Any<string>()).Returns(false);

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.Error.Should().Be(Error.AccesoDenegado);
        await e.Calendarios.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Sin_verificacion_en_dos_pasos_se_niega_el_acceso()
    {
        var e = new EscenarioDeProgramacion();
        e.Usuario.Tiene2FA.Returns(false);

        var r = await e.HandlerDeProgramar().Handle(Comando(e), Ct);

        r.Error.Should().Be(Error.AccesoDenegado);
    }
}

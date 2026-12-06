using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Desembolsos;

/// <summary>HU-44 tarea 2.1: RegistrarFallaDeDesembolsoHandler, RegistrarDevolucionHandler y ReprogramarDesembolsoHandler.</summary>
public class ResolucionDeDesembolsoHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 3, 10, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaEvento = new(2026, 3, 5);
    private static readonly DateOnly NuevaFecha = new(2026, 12, 15);
    private static readonly BecaId Beca = BecaId.Nuevo();
    private static readonly BecarioId Becario = BecarioId.Nuevo();
    private static readonly UniversidadId Universidad = UniversidadId.Nuevo();
    private static readonly Guid ProgramaId = Guid.NewGuid();
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly ICalendarioPorDesembolsoRepository _porDesembolso = Substitute.For<ICalendarioPorDesembolsoRepository>();
    private readonly ICalendarioDesembolsosRepository _calendarios = Substitute.For<ICalendarioDesembolsosRepository>();
    private readonly IBecasParaPagosRepository _becas = Substitute.For<IBecasParaPagosRepository>();
    private readonly IBecaOtorgadaPort _respaldo = Substitute.For<IBecaOtorgadaPort>();
    private readonly IConsultaEstadoBeca _seguimientoSincrono = Substitute.For<IConsultaEstadoBeca>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();

    private CalendarioDeDesembolsos _calendario = null!;
    private DesembolsoId _desembolsoId;

    public ResolucionDeDesembolsoHandlersTests()
    {
        _usuario.UsuarioId.Returns(UsuarioId.Nuevo());
        _usuario.Rol.Returns(RolesDeAscenso.AdministradorFinanciero);
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        _usuario.Tiene2FA.Returns(true);
        _reloj.Ahora.Returns(Ahora);

        ReplicaEnEstado(EstadoDeLaBeca.Activa);
    }

    private static Dinero Usd(decimal monto) => Dinero.Crear(monto, "USD").Valor;

    private void UsarCalendario(params Desembolso[] desembolsos)
    {
        _calendario = CalendarioDeDesembolsos.Reconstituir(
            CalendarioId.Nuevo(), Beca, Becario, PeriodoAcademico.Crear("2026-1").Valor,
            ModalidadDePago.Mensual, Usd(1200m), desembolsos);
        _desembolsoId = desembolsos[0].Id;

        _porDesembolso.ObtenerPorDesembolsoAsync(_desembolsoId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CalendarioDeDesembolsos?>(_calendario));
        _porDesembolso.ObtenerPorDesembolsoConBloqueoAsync(_desembolsoId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<CalendarioDeDesembolsos?>(_calendario));
    }

    private void UsarProgramado(decimal monto = 300m) =>
        UsarCalendario(Desembolso.Reconstituir(
            DesembolsoId.Nuevo(), Usd(monto), new DateOnly(2026, 3, 1),
            Destinatario.ParaBecario(Becario), EstadoDesembolso.Programado, null));

    private void UsarPagado(decimal monto = 300m)
    {
        var pago = DatosDelPago.Crear(
            new DateOnly(2026, 3, 1), Usd(monto), "Transferencia", "REF-PAG-01",
            Destinatario.ParaBecario(Becario)).Valor;
        UsarCalendario(Desembolso.Reconstituir(
            DesembolsoId.Nuevo(), Usd(monto), new DateOnly(2026, 3, 1),
            Destinatario.ParaBecario(Becario), EstadoDesembolso.Pagado, null, pago, Ahora.AddDays(-5)));
    }

    private void UsarDevuelto(decimal pagado = 300m, decimal devuelto = 300m)
    {
        var pago = DatosDelPago.Crear(
            new DateOnly(2026, 3, 1), Usd(pagado), "Transferencia", "REF-PAG-01",
            Destinatario.ParaBecario(Becario)).Valor;
        var devolucion = new DevolucionRegistrada(
            FechaEvento, Usd(devuelto), MotivoDeDevolucion.Crear("Cuenta inexistente").Valor, "DEV-001", Ahora.AddDays(-1));
        UsarCalendario(Desembolso.Reconstituir(
            DesembolsoId.Nuevo(), Usd(pagado), new DateOnly(2026, 3, 1),
            Destinatario.ParaBecario(Becario), EstadoDesembolso.Devuelto, null, pago, Ahora.AddDays(-5),
            devolucion: devolucion));
    }

    private void ReplicaEnEstado(EstadoDeLaBeca? estado, UniversidadId? universidad = null)
    {
        BecaParaPagos? replica = estado is null
            ? null
            : new BecaParaPagos(
                Beca, Becario, ProgramaId, universidad ?? Universidad, estado.Value,
                Usd(1200m), PeriodoAcademico.Crear("2026-1").Valor, false, true, 1, Ahora);
        _becas.ObtenerAsync(Beca, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(replica));
    }

    private RegistrarFallaDeDesembolsoHandler FallaHandler() =>
        new(_usuario, _porDesembolso, _calendarios, _reloj);

    private RegistrarDevolucionHandler DevolucionHandler() =>
        new(_usuario, _porDesembolso, _calendarios, _reloj);

    private ReprogramarDesembolsoHandler ReprogramarHandler() =>
        new(_usuario, _porDesembolso, _calendarios, _becas, _respaldo, _reloj);

    // ── RegistrarFallaDeDesembolsoHandler ────────────────────────────────────

    [Fact]
    public async Task CA_44_2_RegistrarFalla_bloquea_el_calendario_marca_Fallido_y_guarda()
    {
        UsarProgramado(300m);

        var resultado = await FallaHandler().Handle(
            new RegistrarFallaDeDesembolso(_desembolsoId.Valor, FechaEvento, "  Cuenta bloqueada  "), Ct);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Id.Should().Be(_desembolsoId.Valor);
        resultado.Valor.Estado.Should().Be("Fallido");
        resultado.Valor.Monto.Should().Be(300m);
        _calendario.EventosPendientes.OfType<DesembolsoFallido>().Should().ContainSingle()
            .Which.Motivo.Should().Be("Cuenta bloqueada");

        Received.InOrder(() =>
        {
            _porDesembolso.ObtenerPorDesembolsoConBloqueoAsync(_desembolsoId, Arg.Any<CancellationToken>());
            _calendarios.ActualizarAsync(_calendario, Arg.Any<CancellationToken>());
        });
    }

    [Fact]
    public async Task RegistrarFalla_en_estado_distinto_de_Programado_o_sin_motivo_no_guarda()
    {
        UsarPagado(300m);
        var enPagado = await FallaHandler().Handle(
            new RegistrarFallaDeDesembolso(_desembolsoId.Valor, FechaEvento, "Error"), Ct);
        enPagado.Error.Codigo.Should().Be("Desembolso.TransicionNoPermitida");

        UsarProgramado(300m);
        var sinMotivo = await FallaHandler().Handle(
            new RegistrarFallaDeDesembolso(_desembolsoId.Valor, FechaEvento, " "), Ct);
        sinMotivo.Error.Codigo.Should().Be("Desembolso.MotivoObligatorio");

        await _calendarios.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
    }

    [Fact]
    public async Task RegistrarFalla_valida_autorizacion_existencia_y_validador()
    {
        new RegistrarFallaDeDesembolsoValidator()
            .Validate(new RegistrarFallaDeDesembolso(Guid.Empty, FechaEvento, "Error"))
            .IsValid.Should().BeFalse();

        var inexistente = await FallaHandler().Handle(
            new RegistrarFallaDeDesembolso(Guid.NewGuid(), FechaEvento, "Error"), Ct);
        inexistente.Error.Codigo.Should().Be(Error.NoEncontrado("x").Codigo);

        _usuario.Tiene2FA.Returns(false);
        var sin2Fa = await FallaHandler().Handle(
            new RegistrarFallaDeDesembolso(Guid.NewGuid(), FechaEvento, "Error"), Ct);
        sin2Fa.Error.Should().Be(Error.AccesoDenegado);
    }

    // ── RegistrarDevolucionHandler ───────────────────────────────────────────

    [Fact]
    public async Task CA_44_1_RegistrarDevolucion_marca_Devuelto_guarda_y_publica_DesembolsoDevuelto()
    {
        UsarPagado(300m);

        var resultado = await DevolucionHandler().Handle(
            new RegistrarDevolucion(_desembolsoId.Valor, FechaEvento, 300m, "USD", "Titular distinto", "DEV-7788"), Ct);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Id.Should().Be(_desembolsoId.Valor);
        resultado.Valor.Estado.Should().Be("Devuelto");
        var evento = _calendario.EventosPendientes.OfType<DesembolsoDevuelto>().Should().ContainSingle().Subject;
        evento.MontoDevuelto.Should().Be(300m);
        evento.Motivo.Should().Be("Titular distinto");
        evento.Referencia.Should().Be("DEV-7788");
        await _calendarios.Received(1).ActualizarAsync(_calendario, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Devolucion_parcial_sin_moneda_usa_la_del_calendario_y_FA_2_o_monto_excedido_no_guardan()
    {
        UsarPagado(300m);

        var sinMotivo = await DevolucionHandler().Handle(
            new RegistrarDevolucion(_desembolsoId.Valor, FechaEvento, 100m, null, "", "DEV-1"), Ct);
        sinMotivo.Error.Codigo.Should().Be("Desembolso.MotivoObligatorio");

        var excedido = await DevolucionHandler().Handle(
            new RegistrarDevolucion(_desembolsoId.Valor, FechaEvento, 350m, null, "Cuenta cerrada", "DEV-1"), Ct);
        excedido.Error.Codigo.Should().Be("Desembolso.DevolucionSuperaLoPagado");

        await _calendarios.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);

        var parcial = await DevolucionHandler().Handle(
            new RegistrarDevolucion(_desembolsoId.Valor, FechaEvento, 100m, null, "Reverso parcial", "DEV-PAR"), Ct);
        parcial.EsExito.Should().BeTrue();
        _calendario.Desembolsado().Should().Be(Usd(200m));
        await _calendarios.Received(1).ActualizarAsync(_calendario, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task RegistrarDevolucion_valida_autorizacion_existencia_y_validador()
    {
        new RegistrarDevolucionValidator()
            .Validate(new RegistrarDevolucion(Guid.Empty, FechaEvento, 100m, "USD", "Motivo", "DEV-1"))
            .IsValid.Should().BeFalse();

        var inexistente = await DevolucionHandler().Handle(
            new RegistrarDevolucion(Guid.NewGuid(), FechaEvento, 100m, "USD", "Motivo", "DEV-1"), Ct);
        inexistente.Error.Codigo.Should().Be(Error.NoEncontrado("x").Codigo);

        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(false);
        var sinPermiso = await DevolucionHandler().Handle(
            new RegistrarDevolucion(Guid.NewGuid(), FechaEvento, 100m, "USD", "Motivo", "DEV-1"), Ct);
        sinPermiso.Error.Should().Be(Error.AccesoDenegado);
    }

    // ── ReprogramarDesembolsoHandler ─────────────────────────────────────────

    [Fact]
    public async Task CA_44_3_Reprogramar_lee_el_estado_desde_la_replica_sin_consultar_Seguimiento_sincrono()
    {
        UsarDevuelto(pagado: 300m, devuelto: 100m);
        ReplicaEnEstado(EstadoDeLaBeca.Activa);

        var resultado = await ReprogramarHandler().Handle(
            new ReprogramarDesembolso(_desembolsoId.Valor, NuevaFecha), Ct);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Cancelado.Should().BeFalse();
        resultado.Valor.Origen.Estado.Should().Be("Devuelto");
        resultado.Valor.Nuevo.Should().NotBeNull();
        resultado.Valor.Nuevo!.Estado.Should().Be("Programado");
        resultado.Valor.Nuevo.Monto.Should().Be(100m);
        resultado.Valor.Nuevo.Fecha.Should().Be(NuevaFecha);

        await _becas.Received(1).ObtenerAsync(Beca, Arg.Any<CancellationToken>());
        await _respaldo.DidNotReceiveWithAnyArgs().ObtenerAsync(default, default);
        await _seguimientoSincrono.DidNotReceiveWithAnyArgs().EstadoParaPagosAsync(default, default);
        await _calendarios.Received(1).ActualizarAsync(_calendario, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Si_la_replica_no_tiene_la_beca_Reprogramar_usa_IBecaOtorgadaPort_como_respaldo()
    {
        UsarDevuelto(300m, 300m);
        ReplicaEnEstado(null);
        var desdeRespaldo = new BecaParaPagos(
            Beca, Becario, ProgramaId, Universidad, EstadoDeLaBeca.Renovada,
            Usd(1200m), PeriodoAcademico.Crear("2026-1").Valor, false, true, 2, Ahora);
        _respaldo.ObtenerAsync(Beca, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<BecaParaPagos?>(desdeRespaldo));

        var resultado = await ReprogramarHandler().Handle(
            new ReprogramarDesembolso(_desembolsoId.Valor, NuevaFecha), Ct);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Nuevo!.Estado.Should().Be("Programado");
        await _respaldo.Received(1).ObtenerAsync(Beca, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Si_la_beca_no_existe_en_replica_ni_en_respaldo_devuelve_NoEncontrado_sin_bloquear()
    {
        UsarDevuelto(300m, 300m);
        ReplicaEnEstado(null);
        _respaldo.ObtenerAsync(Beca, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<BecaParaPagos?>(null));

        var resultado = await ReprogramarHandler().Handle(
            new ReprogramarDesembolso(_desembolsoId.Valor, NuevaFecha), Ct);

        resultado.Error.Codigo.Should().Be(Error.NoEncontrado("x").Codigo);
        await _porDesembolso.DidNotReceiveWithAnyArgs().ObtenerPorDesembolsoConBloqueoAsync(default, default);
        await _calendarios.DidNotReceiveWithAnyArgs().ActualizarAsync(default!, default);
    }

    [Fact]
    public async Task FA_3_con_beca_Suspendida_crea_el_nuevo_Detenido()
    {
        UsarDevuelto(300m, 300m);
        ReplicaEnEstado(EstadoDeLaBeca.Suspendida);

        var resultado = await ReprogramarHandler().Handle(
            new ReprogramarDesembolso(_desembolsoId.Valor, NuevaFecha), Ct);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Cancelado.Should().BeFalse();
        resultado.Valor.Nuevo!.Estado.Should().Be("Detenido");
        resultado.Valor.Nuevo.Monto.Should().Be(300m);
    }

    [Fact]
    public async Task CA_44_5_con_beca_Revocada_cancela_el_pendiente_y_no_crea_desembolso_nuevo()
    {
        UsarDevuelto(300m, 300m);
        ReplicaEnEstado(EstadoDeLaBeca.Revocada);

        var resultado = await ReprogramarHandler().Handle(
            new ReprogramarDesembolso(_desembolsoId.Valor, NuevaFecha: null), Ct);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Cancelado.Should().BeTrue();
        resultado.Valor.Nuevo.Should().BeNull();
        resultado.Valor.Origen.Estado.Should().Be("Cancelado");
        _calendario.EventosPendientes.OfType<DesembolsoCancelado>().Should().ContainSingle();
        await _calendarios.Received(1).ActualizarAsync(_calendario, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Reprogramar_resuelve_destinatario_opcional_y_rechaza_tope_o_falta_de_permisos()
    {
        UsarDevuelto(300m, 300m);
        var conUniversidad = await ReprogramarHandler().Handle(
            new ReprogramarDesembolso(_desembolsoId.Valor, NuevaFecha, "UniversidadAliada"), Ct);
        conUniversidad.EsExito.Should().BeTrue();
        conUniversidad.Valor.Nuevo!.DestinatarioTipo.Should().Be("UniversidadAliada");
        conUniversidad.Valor.Nuevo.DestinatarioId.Should().Be(Universidad.Valor);

        UsarDevuelto(300m, 300m);
        var tipoInvalido = await ReprogramarHandler().Handle(
            new ReprogramarDesembolso(_desembolsoId.Valor, NuevaFecha, "Desconocido"), Ct);
        tipoInvalido.Error.Codigo.Should().Be("Validacion.Datos");

        // Tope superado -> 422 Calendario.TopeExcedido sin guardar.
        var ocupado = Desembolso.Reconstituir(
            DesembolsoId.Nuevo(), Usd(1000m), new DateOnly(2026, 4, 1),
            Destinatario.ParaBecario(Becario), EstadoDesembolso.Programado, null);
        var devuelto = Desembolso.Reconstituir(
            DesembolsoId.Nuevo(), Usd(300m), new DateOnly(2026, 3, 1),
            Destinatario.ParaBecario(Becario), EstadoDesembolso.Devuelto, null);
        UsarCalendario(devuelto, ocupado);

        var tope = await ReprogramarHandler().Handle(
            new ReprogramarDesembolso(_desembolsoId.Valor, NuevaFecha), Ct);
        tope.Error.Codigo.Should().Be("Calendario.TopeExcedido");

        new ReprogramarDesembolsoValidator()
            .Validate(new ReprogramarDesembolso(Guid.Empty, NuevaFecha))
            .IsValid.Should().BeFalse();

        _usuario.Tiene2FA.Returns(false);
        var sin2Fa = await ReprogramarHandler().Handle(
            new ReprogramarDesembolso(_desembolsoId.Valor, NuevaFecha), Ct);
        sin2Fa.Error.Should().Be(Error.AccesoDenegado);
    }
}

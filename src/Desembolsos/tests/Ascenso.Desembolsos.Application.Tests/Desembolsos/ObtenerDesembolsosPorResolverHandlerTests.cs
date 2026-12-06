using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Desembolsos;

/// <summary>HU-44 tarea 2.2: bandeja "Desembolsos por resolver" y verificación de CA-44.6.</summary>
public class ObtenerDesembolsosPorResolverHandlerTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 3, 10, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaEvento = new(2026, 3, 5);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IDesembolsosPorResolverQueries _queries = Substitute.For<IDesembolsosPorResolverQueries>();

    public ObtenerDesembolsosPorResolverHandlerTests()
    {
        _usuario.UsuarioId.Returns(UsuarioId.Nuevo());
        _usuario.Rol.Returns(RolesDeAscenso.AdministradorFinanciero);
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);
        _usuario.Tiene2FA.Returns(true);
    }

    private ObtenerDesembolsosPorResolverHandler BandejaHandler() => new(_usuario, _queries);
    private ObtenerMontoDesembolsadoHandler DesembolsadoHandler() => new(_usuario, _queries);

    private static Dinero Usd(decimal monto) => Dinero.Crear(monto, "USD").Valor;

    private static DesembolsoPorResolverDto Fila(Guid? programaId = null, string estado = "Fallido") =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), programaId ?? Guid.NewGuid(),
            estado, 300m, "USD", new DateOnly(2026, 3, 1), FechaEvento,
            "Cuenta inexistente", estado == "Devuelto" ? "DEV-01" : null, "Becario", Guid.NewGuid());

    [Fact]
    public async Task Sin_filtro_y_con_filtro_por_programa_devuelve_los_desembolsos_por_resolver()
    {
        var programaId = Guid.NewGuid();
        var fila = Fila(programaId, "Devuelto");
        _queries.ObtenerPorResolverAsync(null, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DesembolsoPorResolverDto>>(new[] { fila }));
        _queries.ObtenerPorResolverAsync(programaId, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DesembolsoPorResolverDto>>(new[] { fila }));

        var sinFiltro = await BandejaHandler().Handle(new ObtenerDesembolsosPorResolver(), Ct);
        sinFiltro.EsExito.Should().BeTrue();
        sinFiltro.Valor.Should().ContainSingle().Which.Should().Be(fila);

        var conPrograma = await BandejaHandler().Handle(new ObtenerDesembolsosPorResolver(programaId), Ct);
        conPrograma.EsExito.Should().BeTrue();
        conPrograma.Valor.Should().ContainSingle().Which.Should().Be(fila);

        await _queries.Received(1).ObtenerPorResolverAsync(null, Arg.Any<CancellationToken>());
        await _queries.Received(1).ObtenerPorResolverAsync(programaId, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Programa_vacio_es_error_de_validacion_sin_consultar()
    {
        var r1 = await BandejaHandler().Handle(new ObtenerDesembolsosPorResolver(Guid.Empty), Ct);
        r1.Error.Codigo.Should().Be("Validacion.Datos");

        var r2 = await DesembolsadoHandler().Handle(new ObtenerMontoDesembolsado(ProgramaId: Guid.Empty), Ct);
        r2.Error.Codigo.Should().Be("Validacion.Datos");

        var r3 = await DesembolsadoHandler().Handle(new ObtenerMontoDesembolsado(BecaId: Guid.Empty), Ct);
        r3.Error.Codigo.Should().Be("Validacion.Datos");

        await _queries.DidNotReceiveWithAnyArgs().ObtenerPorResolverAsync(default, default);
        await _queries.DidNotReceiveWithAnyArgs().ObtenerTotalDesembolsadoAsync(default, default, default);
    }

    [Fact]
    public void Bandeja_muestra_solo_Fallidos_y_Devueltos_sin_resolver_con_el_monto_pendiente()
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var programaId = Guid.NewGuid();
        var dest = Destinatario.ParaBecario(becario);

        var d1 = Desembolso.Reconstituir(DesembolsoId.Nuevo(), Usd(300m), new DateOnly(2026, 3, 1), dest, EstadoDesembolso.Programado, null);
        var d2 = Desembolso.Reconstituir(DesembolsoId.Nuevo(), Usd(300m), new DateOnly(2026, 4, 1), dest, EstadoDesembolso.Pagado, null,
            DatosDelPago.Crear(new DateOnly(2026, 4, 1), Usd(300m), "Transferencia", "REF-2", dest).Valor, Ahora);
        var d3 = Desembolso.Reconstituir(DesembolsoId.Nuevo(), Usd(300m), new DateOnly(2026, 5, 1), dest, EstadoDesembolso.Pagado, null,
            DatosDelPago.Crear(new DateOnly(2026, 5, 1), Usd(300m), "Transferencia", "REF-3", dest).Valor, Ahora);

        var calendario = CalendarioDeDesembolsos.Reconstituir(
            CalendarioId.Nuevo(), beca, becario, PeriodoAcademico.Crear("2026-1").Valor,
            ModalidadDePago.Mensual, Usd(1200m), new[] { d1, d2, d3 });

        calendario.RegistrarFalla(d1.Id, MotivoDeFalla.Crear("Sin fondos").Valor, FechaEvento, Ahora);
        calendario.RegistrarDevolucion(
            d2.Id, Usd(100m), MotivoDeDevolucion.Crear("Devolución parcial").Valor, "DEV-PAR", FechaEvento, Ahora);
        calendario.RegistrarDevolucion(
            d3.Id, Usd(300m), MotivoDeDevolucion.Crear("Cuenta cerrada").Valor, "DEV-TOT", FechaEvento, Ahora);
        calendario.Reprogramar(
            d3.Id, new DateOnly(2026, 12, 15), null,
            new EstadoBecaParaPagos(beca, EstadoDeBecaParaCalendario.Activa), Ahora);

        var bandeja = ProyeccionDeDesembolsosPorResolver.ParaBandeja(calendario, programaId);

        bandeja.Should().HaveCount(2);
        bandeja.Select(x => x.DesembolsoId).Should().Equal(d1.Id.Valor, d2.Id.Valor);
        bandeja.Single(x => x.DesembolsoId == d1.Id.Valor).MontoPorResolver.Should().Be(300m);
        bandeja.Single(x => x.DesembolsoId == d1.Id.Valor).Estado.Should().Be("Fallido");
        bandeja.Single(x => x.DesembolsoId == d2.Id.Valor).MontoPorResolver.Should().Be(100m);
        bandeja.Single(x => x.DesembolsoId == d2.Id.Valor).ReferenciaDevolucion.Should().Be("DEV-PAR");
    }

    [Fact]
    public async Task CA_44_6_Fallido_y_Devuelto_sin_resolver_no_cuentan_como_pagados()
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var dest = Destinatario.ParaBecario(becario);

        // Un Fallido de 300 sin resolver -> desembolsado = 0.
        var fallido = Desembolso.Reconstituir(
            DesembolsoId.Nuevo(), Usd(300m), new DateOnly(2026, 3, 1), dest, EstadoDesembolso.Programado, null);
        var calFallido = CalendarioDeDesembolsos.Reconstituir(
            CalendarioId.Nuevo(), beca, becario, PeriodoAcademico.Crear("2026-1").Valor,
            ModalidadDePago.Mensual, Usd(1200m), new[] { fallido });
        calFallido.RegistrarFalla(fallido.Id, MotivoDeFalla.Crear("Falla bancaria").Valor, FechaEvento, Ahora);

        ProyeccionDeDesembolsosPorResolver.TotalDesembolsado(new[] { calFallido })
            .Should().Be(new MontoDesembolsadoDto(0m, "USD"));

        // Un Pagado de 300 + un Devuelto parcial (pagado 300, devuelto 100) + un Fallido de 300 -> desembolsado = 500.
        var pagado = Desembolso.Reconstituir(
            DesembolsoId.Nuevo(), Usd(300m), new DateOnly(2026, 4, 1), dest, EstadoDesembolso.Pagado, null,
            DatosDelPago.Crear(new DateOnly(2026, 4, 1), Usd(300m), "Transferencia", "REF-1", dest).Valor, Ahora);
        var devueltoParcial = Desembolso.Reconstituir(
            DesembolsoId.Nuevo(), Usd(300m), new DateOnly(2026, 5, 1), dest, EstadoDesembolso.Pagado, null,
            DatosDelPago.Crear(new DateOnly(2026, 5, 1), Usd(300m), "Transferencia", "REF-2", dest).Valor, Ahora);
        var calMixto = CalendarioDeDesembolsos.Reconstituir(
            CalendarioId.Nuevo(), BecaId.Nuevo(), becario, PeriodoAcademico.Crear("2026-1").Valor,
            ModalidadDePago.Mensual, Usd(1200m), new[] { pagado, devueltoParcial });
        calMixto.RegistrarDevolucion(
            devueltoParcial.Id, Usd(100m), MotivoDeDevolucion.Crear("Parcial").Valor, "DEV-2", FechaEvento, Ahora);

        ProyeccionDeDesembolsosPorResolver.TotalDesembolsado(new[] { calFallido, calMixto })
            .Should().Be(new MontoDesembolsadoDto(500m, "USD"));

        // Consulta CQRS ObtenerMontoDesembolsado delega al puerto de lectura (excluyendo Fallidos y Devueltos).
        _queries.ObtenerTotalDesembolsadoAsync(null, beca, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(new MontoDesembolsadoDto(0m, "USD")));
        var consulta = await DesembolsadoHandler().Handle(new ObtenerMontoDesembolsado(BecaId: beca.Valor), Ct);
        consulta.EsExito.Should().BeTrue();
        consulta.Valor.Monto.Should().Be(0m);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(false, true)]
    public async Task Solo_el_Administrador_financiero_con_2FA_puede_consultar(bool tiene2Fa, bool esFinanzas)
    {
        _usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(esFinanzas);
        _usuario.Tiene2FA.Returns(tiene2Fa);

        (await BandejaHandler().Handle(new ObtenerDesembolsosPorResolver(), Ct))
            .Error.Should().Be(Error.AccesoDenegado);
        (await DesembolsadoHandler().Handle(new ObtenerMontoDesembolsado(), Ct))
            .Error.Should().Be(Error.AccesoDenegado);

        await _queries.DidNotReceiveWithAnyArgs().ObtenerPorResolverAsync(default, default);
        await _queries.DidNotReceiveWithAnyArgs().ObtenerTotalDesembolsadoAsync(default, default, default);
    }

    [Fact]
    public async Task Se_despacha_por_MediatR_como_consulta_sin_abrir_transaccion()
    {
        var uow = Substitute.For<IUnidadDeTrabajo>();
        _queries.ObtenerPorResolverAsync(null, Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<DesembolsoPorResolverDto>>(Array.Empty<DesembolsoPorResolverDto>()));

        using var proveedor = new ServiceCollection()
            .AgregarAplicacion()
            .AddSingleton<ILoggerFactory>(NullLoggerFactory.Instance)
            .AddSingleton(typeof(ILogger<>), typeof(NullLogger<>))
            .AddSingleton(_usuario)
            .AddSingleton(_queries)
            .AddSingleton(uow)
            .BuildServiceProvider();
        using var alcance = proveedor.CreateScope();

        var sender = alcance.ServiceProvider.GetRequiredService<ISender>();
        var resultado = await sender.Send(new ObtenerDesembolsosPorResolver(), Ct);

        resultado.EsExito.Should().BeTrue();
        await uow.DidNotReceiveWithAnyArgs().IniciarTransaccionAsync(default);
    }
}

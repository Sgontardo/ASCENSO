using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Desembolsos;

public sealed class ObtenerMisDesembolsosHandlerTests
{
    private readonly IUsuarioActual _usuario = Substitute.For<IUsuarioActual>();
    private readonly IMisDesembolsosQueries _queries = Substitute.For<IMisDesembolsosQueries>();
    private readonly BecarioId _becarioId = BecarioId.Nuevo();

    public ObtenerMisDesembolsosHandlerTests()
    {
        _usuario.TieneRol(RolesDeAscenso.Becario).Returns(true);
        _usuario.BecarioId.Returns(_becarioId);
    }

    private ObtenerMisDesembolsosHandler Handler() => new(_usuario, _queries);

    [Fact]
    public async Task CA_49_1_Devuelve_calendario_con_pagado_pendiente_y_desembolsos()
    {
        var esperado = new MisDesembolsosDto(
            Periodo: "2026-1",
            Moneda: "USD",
            MontoAprobado: 1200m,
            TotalPagado: 300m,
            Pendiente: 900m,
            EstadoDeLaBeca: "Activa",
            TieneCalendario: true,
            MensajeSinCalendario: null,
            Desembolsos: new[]
            {
                new MiDesembolsoDto(Guid.NewGuid(), new DateOnly(2026, 2, 15), 300m, "USD", "yo", "Pagado",
                    new DateOnly(2026, 2, 15), "REF-001", false, null, null),
                new MiDesembolsoDto(Guid.NewGuid(), new DateOnly(2026, 3, 15), 300m, "USD", "yo", "Programado",
                    null, null, false, null, null),
                new MiDesembolsoDto(Guid.NewGuid(), new DateOnly(2026, 4, 15), 300m, "USD", "mi universidad", "Programado",
                    null, null, false, null, null),
                new MiDesembolsoDto(Guid.NewGuid(), new DateOnly(2026, 5, 15), 300m, "USD", "yo", "Programado",
                    null, null, false, null, null)
            },
            Suspension: null,
            AccionesPendientes: Array.Empty<AccionPendienteDto>(),
            PeriodosDisponibles: new[] { "2026-1" });

        _queries.ObtenerMisDesembolsosAsync(_becarioId, null, Arg.Any<CancellationToken>()).Returns(esperado);

        var resultado = await Handler().Handle(new ObtenerMisDesembolsos(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.MontoAprobado.Should().Be(1200m);
        resultado.Valor.TotalPagado.Should().Be(300m);
        resultado.Valor.Pendiente.Should().Be(900m);
        resultado.Valor.Desembolsos.Should().HaveCount(4);
        resultado.Valor.Desembolsos[0].FechaDePago.Should().Be(new DateOnly(2026, 2, 15));
        resultado.Valor.Desembolsos[0].ReferenciaDePago.Should().Be("REF-001");
        resultado.Valor.Desembolsos[2].Destinatario.Should().Be("mi universidad");
    }

    [Fact]
    public async Task CA_49_2_Devuelto_expone_motivo_y_accion_esperada()
    {
        var esperado = new MisDesembolsosDto(
            "2026-1", "USD", 600m, 0m, 300m, "Activa", true, null,
            new[]
            {
                new MiDesembolsoDto(Guid.NewGuid(), new DateOnly(2026, 2, 15), 300m, "USD", "yo", "Devuelto",
                    null, null, true, "Cuenta inexistente", "Verifique y actualice sus datos de pago."),
                new MiDesembolsoDto(Guid.NewGuid(), new DateOnly(2026, 3, 15), 300m, "USD", "yo", "Programado",
                    null, null, false, null, null)
            },
            null, Array.Empty<AccionPendienteDto>(), new[] { "2026-1" });

        _queries.ObtenerMisDesembolsosAsync(_becarioId, null, Arg.Any<CancellationToken>()).Returns(esperado);

        var resultado = await Handler().Handle(new ObtenerMisDesembolsos(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        var devuelto = resultado.Valor.Desembolsos[0];
        devuelto.RequiereAtencion.Should().BeTrue();
        devuelto.Motivo.Should().Be("Cuenta inexistente");
        devuelto.AccionEsperada.Should().Contain("datos de pago");
    }

    [Fact]
    public async Task CA_49_3_Beca_suspendida_expone_detenidos_motivo_y_accion_esperada()
    {
        var esperado = new MisDesembolsosDto(
            "2026-1", "USD", 600m, 0m, 600m, "Suspendida", true, null,
            new[]
            {
                new MiDesembolsoDto(Guid.NewGuid(), new DateOnly(2026, 3, 15), 300m, "USD", "yo", "Detenido",
                    null, null, false, null, null),
                new MiDesembolsoDto(Guid.NewGuid(), new DateOnly(2026, 4, 15), 300m, "USD", "yo", "Detenido",
                    null, null, false, null, null)
            },
            new SuspensionDeMiBecaDto(
                "Promedio por debajo del mínimo",
                "Entregar constancia de recuperación académica",
                new DateOnly(2026, 6, 1),
                false),
            Array.Empty<AccionPendienteDto>(),
            new[] { "2026-1" });

        _queries.ObtenerMisDesembolsosAsync(_becarioId, null, Arg.Any<CancellationToken>()).Returns(esperado);

        var resultado = await Handler().Handle(new ObtenerMisDesembolsos(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.EstadoDeLaBeca.Should().Be("Suspendida");
        resultado.Valor.Desembolsos.Should().OnlyContain(d => d.Estado == "Detenido");
        resultado.Valor.Suspension.Should().NotBeNull();
        resultado.Valor.Suspension!.Motivo.Should().Be("Promedio por debajo del mínimo");
        resultado.Valor.Suspension.AccionEsperada.Should().Contain("constancia");
    }

    [Fact]
    public async Task FA_1_Sin_calendario_devuelve_pendiente_cero_y_accion_registrar_datos()
    {
        var esperado = new MisDesembolsosDto(
            "2026-1", "USD", 1200m, 0m, 0m, "Activa", false,
            "Los desembolsos de este periodo aún no se han programado.",
            Array.Empty<MiDesembolsoDto>(),
            null,
            new[] { new AccionPendienteDto("RegistrarDatosDePago", "Debe registrar sus datos de pago para recibir los desembolsos.") },
            new[] { "2026-1" });

        _queries.ObtenerMisDesembolsosAsync(_becarioId, null, Arg.Any<CancellationToken>()).Returns(esperado);

        var resultado = await Handler().Handle(new ObtenerMisDesembolsos(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.TieneCalendario.Should().BeFalse();
        resultado.Valor.Pendiente.Should().Be(0m);
        resultado.Valor.Desembolsos.Should().BeEmpty();
        resultado.Valor.AccionesPendientes.Should().ContainSingle(a => a.Codigo == "RegistrarDatosDePago");
    }

    [Fact]
    public async Task Consulta_un_periodo_anterior_normalizando_el_codigo()
    {
        var periodoAnterior = PeriodoAcademico.Crear("2025-2").Valor;
        var esperado = new MisDesembolsosDto(
            "2025-2", "USD", 1000m, 1000m, 0m, "Activa", true, null,
            Array.Empty<MiDesembolsoDto>(), null, Array.Empty<AccionPendienteDto>(), new[] { "2026-1", "2025-2" });

        _queries.ObtenerMisDesembolsosAsync(_becarioId, periodoAnterior, Arg.Any<CancellationToken>()).Returns(esperado);

        var resultado = await Handler().Handle(new ObtenerMisDesembolsos("2025-II"), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Periodo.Should().Be("2025-2");
        await _queries.Received(1).ObtenerMisDesembolsosAsync(_becarioId, periodoAnterior, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task CA_49_4_Usa_siempre_el_becarioId_del_token_y_deniega_sin_rol_o_sin_claim()
    {
        _usuario.TieneRol(RolesDeAscenso.Becario).Returns(false);

        var sinRol = await Handler().Handle(new ObtenerMisDesembolsos(), CancellationToken.None);

        sinRol.EsFallo.Should().BeTrue();
        sinRol.Error.Should().Be(Error.AccesoDenegado);
        await _queries.DidNotReceiveWithAnyArgs().ObtenerMisDesembolsosAsync(default, default, default);

        _usuario.TieneRol(RolesDeAscenso.Becario).Returns(true);
        _usuario.BecarioId.Returns((BecarioId?)null);

        var sinClaim = await Handler().Handle(new ObtenerMisDesembolsos(), CancellationToken.None);

        sinClaim.EsFallo.Should().BeTrue();
        sinClaim.Error.Should().Be(Error.AccesoDenegado);
        await _queries.DidNotReceiveWithAnyArgs().ObtenerMisDesembolsosAsync(default, default, default);
    }

    [Fact]
    public async Task Periodo_invalido_devuelve_error_de_validacion_400()
    {
        var resultado = await Handler().Handle(new ObtenerMisDesembolsos("no-es-periodo"), CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Validacion.Datos");
        await _queries.DidNotReceiveWithAnyArgs().ObtenerMisDesembolsosAsync(default, default, default);
    }

    [Fact]
    public async Task Sin_datos_para_el_periodo_devuelve_404()
    {
        var periodo = PeriodoAcademico.Crear("2024-1").Valor;
        _queries.ObtenerMisDesembolsosAsync(_becarioId, periodo, Arg.Any<CancellationToken>())
            .Returns((MisDesembolsosDto?)null);

        var resultado = await Handler().Handle(new ObtenerMisDesembolsos("2024-1"), CancellationToken.None);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("General.NoEncontrado");
    }
}

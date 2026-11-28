using Ascenso.Programas.Application.Donantes;
using Ascenso.Programas.Application.Programas.Aportes;
using Ascenso.Programas.Application.Tests.Donantes;
using Ascenso.Programas.Application.Tests.Events;
using Ascenso.Programas.Domain.Donantes;
using Ascenso.Programas.Domain.Programas.Events;
using MediatR;

namespace Ascenso.Programas.Application.Tests.Programas.Aportes;

/// <summary>
/// HU-29 tareas 3.2 y 3.3: registrar aportes y ajustes (CA-29.2, CA-29.5, FA-2 a FA-5, RN-03) y consultarlos (CA-29.3).
/// </summary>
public class AportesHandlersTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 22, 12, 0, 0, TimeSpan.Zero);
    private static readonly Guid Periodo = Guid.NewGuid();

    private readonly IProgramaRepository _programas = Substitute.For<IProgramaRepository>();
    private readonly IDonanteRepository _donantes = Substitute.For<IDonanteRepository>();
    private readonly IPeriodoAcademicoReader _periodos = Substitute.For<IPeriodoAcademicoReader>();
    private readonly IPublisher _publisher = Substitute.For<IPublisher>();
    private readonly IUsuarioActual _finanzas = Substitute.For<IUsuarioActual>();
    private readonly IReloj _reloj = Substitute.For<IReloj>();
    private readonly ProgramaDeBeca _programa;
    private readonly Donante _donante = DonantesHandlersTests.DonanteExistente();

    public AportesHandlersTests()
    {
        _finanzas.UsuarioId.Returns(Guid.NewGuid());
        _finanzas.Rol.Returns("AdministradorFinanciero");
        _reloj.Ahora.Returns(Ahora);
        _programa = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Excelencia").Valor, null, Guid.NewGuid(), Cobertura.Total(),
            Cupo.Crear(10).Valor, DuracionEnPeriodos.Crear(4).Valor, false, false, Guid.NewGuid(),
            [new NuevoAporte(_donante.Id, Dinero.Crear(50_000m).Valor)], Ahora).Valor;
        _programa.LimpiarEventos();
        _programas.ObtenerPorIdAsync(_programa.Id, Arg.Any<CancellationToken>()).Returns(_programa);
        _donantes.ObtenerPorIdAsync(_donante.Id, Arg.Any<CancellationToken>()).Returns(_donante);
        _periodos.ExisteAsync(Periodo, Arg.Any<CancellationToken>()).Returns(true);
    }

    private RegistrarAporteHandler Aportar() => new(_programas, _donantes, _periodos, _finanzas, _reloj, _publisher);
    private RegistrarAjusteDeAporteHandler Ajustar() => new(_programas, _finanzas, _reloj, _publisher);

    private RegistrarAporteCommand Aporte(decimal monto = 10_000m, Guid? donante = null, Guid? periodo = null)
        => new(_programa.Id, donante ?? _donante.Id, periodo ?? Periodo, monto, Ahora.AddDays(-1), "Acuerdo 2026-15");

    // ── Aportes ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Aporte_CA292_FA2_SumaAlPresupuestoYPublicaAporteRegistrado()
    {
        var r = await Aportar().Handle(Aporte(10_000m), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.PresupuestoTotal.Should().Be(60_000m);
        r.Valor.ProgramaId.Should().Be(_programa.Id);
        _programa.Aportes.Should().Contain(a => a.Id == r.Valor.AporteId && a.RegistradoPor == _finanzas.UsuarioId);
        await _publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<AporteRegistrado>(o, n => n.DomainEvent.Monto == 10_000m && n.ActorRol == "AdministradorFinanciero")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Aporte_PeriodoInexistente_EsFallo()
    {
        (await Aportar().Handle(Aporte(periodo: Guid.NewGuid()), CancellationToken.None)).Error.Should().Be(ProgramaErrors.PeriodoInexistente);
    }

    [Fact]
    public async Task Aporte_DonanteNoRegistrado_EsFallo()
    {
        (await Aportar().Handle(Aporte(donante: Guid.NewGuid()), CancellationToken.None)).Error.Should().Be(ProgramaErrors.DonanteNoRegistrado);
    }

    [Fact]
    public async Task Aporte_FA5_DonanteInactivo_EsFalloYNoSuma()
    {
        _donante.Desactivar(Ahora);

        var r = await Aportar().Handle(Aporte(), CancellationToken.None);

        r.Error.Should().Be(DonanteErrors.Inactivo);
        _programa.PresupuestoTotal.Valor.Should().Be(50_000m);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public async Task Aporte_FA3_MontoInvalido_EsFallo(decimal monto)
    {
        (await Aportar().Handle(Aporte(monto), CancellationToken.None)).Error.Should().Be(AporteErrors.MontoInvalido);
    }

    [Fact]
    public async Task Aporte_MontoConMasDeDosDecimales_EsFallo()
    {
        (await Aportar().Handle(Aporte(10.555m), CancellationToken.None)).EsFallo.Should().BeTrue();
    }

    [Fact]
    public async Task Aporte_ProgramaInexistente_NoEncontrado()
    {
        (await Aportar().Handle(Aporte() with { ProgramaId = Guid.NewGuid() }, CancellationToken.None))
            .Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    [Fact]
    public async Task Aporte_FallaElPrimerAporte_ElDonanteSigueRegistradoYActivo()
    {
        // El alta del donante y del aporte son operaciones independientes: un aporte fallido no toca al donante.
        await Aportar().Handle(Aporte(0m), CancellationToken.None);

        _donante.Estado.Should().Be(EstadoDonante.Activo);
        await _donantes.DidNotReceiveWithAnyArgs().AgregarAsync(default!, default);
    }

    [Fact]
    public async Task Aporte_RN03_FallaDeLaBitacora_RevierteSinConfirmar()
    {
        _publisher.Publish(default!, default).ReturnsForAnyArgs(Task.FromException(new InvalidOperationException("BD caída")));
        var uow = Substitute.For<IUnitOfWork>();
        var tx = Substitute.For<ITransaction>();
        uow.BeginAsync(Arg.Any<CancellationToken>()).Returns(tx);
        var cmd = Aporte();

        var accion = () => new TransaccionBehavior<RegistrarAporteCommand, Result<AporteNuevoDto>>(uow)
            .Handle(cmd, () => Aportar().Handle(cmd, CancellationToken.None), CancellationToken.None);

        await accion.Should().ThrowAsync<InvalidOperationException>();
        await tx.Received(1).RollbackAsync(Arg.Any<CancellationToken>());
        await uow.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    // ── Ajustes ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Ajuste_FA4_RegistraYPublicaAporteAjustadoConLaJustificacion()
    {
        var aporte = _programa.Aportes.Single();

        var r = await Ajustar().Handle(
            new RegistrarAjusteDeAporteCommand(_programa.Id, aporte.Id, -2_000m, "Error de transcripción"), CancellationToken.None);

        r.EsExito.Should().BeTrue();
        r.Valor.PresupuestoTotal.Should().Be(48_000m);
        await _publisher.Received(1).Publish(
            Arg.Is<object>(o => NotificacionDe.Es<AporteAjustado>(o, n => n.Justificacion == "Error de transcripción")),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Ajuste_CA295_DisponibleInsuficiente_EsFallo()
    {
        var r = await Ajustar().Handle(
            new RegistrarAjusteDeAporteCommand(_programa.Id, _programa.Aportes.Single().Id, -80_000m, "Corrección grande"), CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.DisponibleInsuficiente);
        await _publisher.DidNotReceiveWithAnyArgs().Publish(default!, default);
    }

    [Theory]
    [InlineData(0, "Justificación válida", "Ajuste.MontoInvalido")]
    [InlineData(-10, "abc", "Ajuste.JustificacionInvalida")]
    [InlineData(-10, null, "Ajuste.JustificacionInvalida")]
    public async Task Ajuste_DatosInvalidos_EsFallo(decimal monto, string? justificacion, string codigo)
    {
        var r = await Ajustar().Handle(
            new RegistrarAjusteDeAporteCommand(_programa.Id, _programa.Aportes.Single().Id, monto, justificacion), CancellationToken.None);

        r.Error.Codigo.Should().Be(codigo);
    }

    [Fact]
    public async Task Ajuste_AporteDeOtroPrograma_EsFallo()
    {
        (await Ajustar().Handle(new RegistrarAjusteDeAporteCommand(_programa.Id, Guid.NewGuid(), -10m, "Corrección"), CancellationToken.None))
            .Error.Should().Be(AporteErrors.Inexistente);
    }

    [Fact]
    public async Task Ajuste_ProgramaInexistente_NoEncontrado()
    {
        (await Ajustar().Handle(new RegistrarAjusteDeAporteCommand(Guid.NewGuid(), Guid.NewGuid(), -10m, "Corrección"), CancellationToken.None))
            .Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    // ── CA-29.3: consultas ────────────────────────────────────────────────────

    [Fact]
    public async Task Consultar_CA293_DelegaElCriterioEnElLector()
    {
        var lector = Substitute.For<IAportesReader>();
        var dto = new AporteConAjustesDto(Guid.NewGuid(), _programa.Id, "Beca Excelencia", _donante.Id, "Empresas Polar", Periodo, 10_000m,
            Ahora, "Acuerdo", [new AjusteDto(Guid.NewGuid(), -2_000m, "Error", Ahora)], 8_000m);
        lector.ObtenerAsync(Arg.Is<CriterioDeAportes>(c => c.DonanteId == _donante.Id), Arg.Any<CancellationToken>()).Returns([dto]);

        var r = await new ObtenerAportesHandler(lector).Handle(new ObtenerAportesQuery(_donante.Id, null, null), CancellationToken.None);

        r.Valor.Should().ContainSingle().Which.Should().Be(dto);
        r.Valor[0].Neto.Should().Be(8_000m);
        r.Valor[0].Ajustes.Should().ContainSingle();
    }

    [Fact]
    public void Consultar_SinCriterio_EsInvalido()
    {
        new ObtenerAportesValidator().Validate(new ObtenerAportesQuery(null, null, null)).IsValid.Should().BeFalse();
    }

    [Theory]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, true)]
    public void Consultar_ConUnCriterio_EsValido(bool porDonante, bool porPrograma, bool porPeriodo)
    {
        var q = new ObtenerAportesQuery(porDonante ? Guid.NewGuid() : null, porPrograma ? Guid.NewGuid() : null, porPeriodo ? Guid.NewGuid() : null);

        new ObtenerAportesValidator().Validate(q).IsValid.Should().BeTrue();
    }

    // ── Validadores de formato ────────────────────────────────────────────────

    [Fact]
    public void ValidadorAporte_AcumulaErrores()
    {
        var errores = new RegistrarAporteValidator()
            .Validate(new RegistrarAporteCommand(Guid.Empty, Guid.Empty, Guid.Empty, 0m, null, "")).Errors;

        errores.Select(e => e.PropertyName).Should().Contain(
            ["ProgramaId", "DonanteId", "PeriodoAcademicoId", "Monto", "FechaDelAporte", "ReferenciaDelAcuerdo"]);
    }

    [Fact]
    public void ValidadorAjuste_AcumulaErrores()
    {
        var errores = new RegistrarAjusteDeAporteValidator()
            .Validate(new RegistrarAjusteDeAporteCommand(Guid.Empty, Guid.Empty, 0m, "")).Errors;

        errores.Select(e => e.PropertyName).Should().Contain(["ProgramaId", "AporteId", "Monto", "Justificacion"]);
    }
}

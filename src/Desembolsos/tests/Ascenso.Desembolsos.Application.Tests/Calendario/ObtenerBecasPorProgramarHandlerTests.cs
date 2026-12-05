using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Calendario;

public class ObtenerBecasPorProgramarHandlerTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private static BecaPorProgramarDto Fila() => new(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 1200m, "USD", "2026-1", true);

    [Fact]
    public async Task Con_periodo_indicado_consulta_la_bandeja_de_ese_periodo()
    {
        var e = new EscenarioDeProgramacion();
        var fila = Fila();
        e.Queries.ObtenerBecasPorProgramarAsync(Arg.Any<PeriodoAcademico>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<BecaPorProgramarDto>>(new[] { fila }));

        var r = await e.HandlerDeBandeja().Handle(new ObtenerBecasPorProgramar("2026-1"), Ct);

        r.EsExito.Should().BeTrue();
        r.Valor.Should().ContainSingle().Which.Should().Be(fila);
        await e.Queries.Received(1).ObtenerBecasPorProgramarAsync(
            Arg.Is<PeriodoAcademico>(p => p.Codigo == "2026-1"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Sin_periodo_usa_el_periodo_actual()
    {
        var e = new EscenarioDeProgramacion();
        e.Queries.ObtenerBecasPorProgramarAsync(Arg.Any<PeriodoAcademico>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<IReadOnlyList<BecaPorProgramarDto>>(Array.Empty<BecaPorProgramarDto>()));

        var r = await e.HandlerDeBandeja().Handle(new ObtenerBecasPorProgramar(null), Ct);

        r.EsExito.Should().BeTrue();
        r.Valor.Should().BeEmpty();
        await e.Periodos.Received(1).ObtenerActualAsync(Arg.Any<CancellationToken>());
        await e.Queries.Received(1).ObtenerBecasPorProgramarAsync(
            Arg.Is<PeriodoAcademico>(p => p.Codigo == "2026-1"), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Periodo_con_formato_invalido_es_error_de_validacion()
    {
        var e = new EscenarioDeProgramacion();

        var r = await e.HandlerDeBandeja().Handle(new ObtenerBecasPorProgramar("abc"), Ct);

        r.Error.Codigo.Should().Be("Validacion.Datos");
        await e.Queries.DidNotReceiveWithAnyArgs().ObtenerBecasPorProgramarAsync(default!, default);
    }

    [Fact]
    public async Task Periodo_inexistente_es_NoEncontrado()
    {
        var e = new EscenarioDeProgramacion();
        e.Periodos.ObtenerAsync(Arg.Any<PeriodoAcademico>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PeriodoDelCalendario?>(null));

        var r = await e.HandlerDeBandeja().Handle(new ObtenerBecasPorProgramar("2030-1"), Ct);

        r.Error.Codigo.Should().Be("General.NoEncontrado");
    }

    [Fact]
    public async Task Sin_periodo_actual_es_NoEncontrado()
    {
        var e = new EscenarioDeProgramacion();
        e.Periodos.ObtenerActualAsync(Arg.Any<CancellationToken>())
            .Returns(Task.FromResult<PeriodoDelCalendario?>(null));

        var r = await e.HandlerDeBandeja().Handle(new ObtenerBecasPorProgramar(null), Ct);

        r.Error.Codigo.Should().Be("General.NoEncontrado");
    }

    [Fact]
    public async Task Sin_el_rol_de_administrador_financiero_se_niega_el_acceso()
    {
        var e = new EscenarioDeProgramacion();
        e.Usuario.TieneRol(Arg.Any<string>()).Returns(false);

        var r = await e.HandlerDeBandeja().Handle(new ObtenerBecasPorProgramar("2026-1"), Ct);

        r.Error.Should().Be(Error.AccesoDenegado);
        await e.Queries.DidNotReceiveWithAnyArgs().ObtenerBecasPorProgramarAsync(default!, default);
    }

    [Fact]
    public async Task Sin_verificacion_en_dos_pasos_se_niega_el_acceso()
    {
        var e = new EscenarioDeProgramacion();
        e.Usuario.Tiene2FA.Returns(false);

        var r = await e.HandlerDeBandeja().Handle(new ObtenerBecasPorProgramar("2026-1"), Ct);

        r.Error.Should().Be(Error.AccesoDenegado);
    }
}

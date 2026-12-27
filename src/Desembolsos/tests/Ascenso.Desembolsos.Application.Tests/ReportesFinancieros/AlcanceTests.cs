using Xunit;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using NSubstitute;

public class AlcanceTests
{
    [Fact]
    public void AlcanceDeReportes_ParaCoordinador_FiltraSusProgramas()
    {
        var propio = Guid.NewGuid();
        Assert.Null(AlcanceDelProgramaBehavior.Filtrar([Guid.NewGuid()], [propio]));
        Assert.Equal(new[] { propio }, AlcanceDelProgramaBehavior.Filtrar(null, [propio]));
        Assert.Null(AlcanceDelProgramaBehavior.Filtrar(null, []));
    }

    [Fact]
    public async Task Coordinador_con_alcance_global_puede_generar_reporte_en_segundo_plano()
    {
        var id = Guid.NewGuid();
        var usuario = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var criterios = new Criterios(null, ["2026-1"], null, false, null);

        var reportes = Substitute.For<IReportes>();
        reportes.Iniciar(id, Arg.Any<CancellationToken>())
            .Returns(new SolicitudGuardada(id, usuario, "Coordinador", criterios, SegundoPlano: true));

        var presupuesto = Substitute.For<IPresupuestoProgramaPort>();
        presupuesto.Listar(Arg.Any<CancellationToken>()).Returns([programa]);
        presupuesto.ObtenerResumen(programa, "2026-1", Arg.Any<CancellationToken>())
            .Returns(new Presupuesto(programa, "Programa A", "2026-1", "USD", 1000, 500, 300, 0, 0, []));

        var consultas = Substitute.For<IReporteFinancieroQueries>();
        consultas.Leer(programa, "2026-1", "USD", Arg.Any<CancellationToken>())
            .Returns(new CifrasLocales(200, new Dictionary<string, int>(), new Dictionary<string, decimal>(), 0, 0, new Dictionary<string, decimal>()));

        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(DateTimeOffset.UtcNow);

        var alcance = Substitute.For<IAlcanceDeProgramasGlobal>();
        alcance.ObtenerAlcance(usuario, Arg.Any<CancellationToken>())
            .Returns(new AlcancePermitido(true, []));

        var generador = new GeneradorDeReporteFinanciero(
            reportes, presupuesto, consultas, reloj, [], Substitute.For<IAlmacenDeArchivos>(), alcance);

        await generador.Ejecutar(id, CancellationToken.None);

        await reportes.Received(1).Completar(
            Arg.Is<RespuestaReporte>(r => r.Id == id && r.Estado == "Completado" && r.Filas!.Length == 1),
            null,
            Arg.Any<CancellationToken>());
        await reportes.DidNotReceive().Fallar(Arg.Any<Guid>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Coordinador_sin_alcance_global_rechaza_programa_no_autorizado_en_segundo_plano()
    {
        var id = Guid.NewGuid();
        var usuario = Guid.NewGuid();
        var autorizado = Guid.NewGuid();
        var ajeno = Guid.NewGuid();
        var criterios = new Criterios([ajeno], ["2026-1"], null, false, null);

        var reportes = Substitute.For<IReportes>();
        reportes.Iniciar(id, Arg.Any<CancellationToken>())
            .Returns(new SolicitudGuardada(id, usuario, "Coordinador", criterios, SegundoPlano: true));

        var alcance = Substitute.For<IAlcanceDeProgramasGlobal>();
        alcance.ObtenerAlcance(usuario, Arg.Any<CancellationToken>())
            .Returns(new AlcancePermitido(false, [autorizado]));

        var generador = new GeneradorDeReporteFinanciero(
            reportes, Substitute.For<IPresupuestoProgramaPort>(), Substitute.For<IReporteFinancieroQueries>(),
            Substitute.For<IReloj>(), [], Substitute.For<IAlmacenDeArchivos>(), alcance);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() => generador.Ejecutar(id, CancellationToken.None));
        await reportes.Received(1).Fallar(id, Arg.Any<CancellationToken>());
    }
}

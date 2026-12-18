using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using NSubstitute;
using Xunit;

public class AlertarReportesNoEntregadosTests
{
    [Theory]
    [InlineData("PausaSolicitada", 1, 30, false)]
    [InlineData("PausaSolicitada", 2, 30, true)]
    [InlineData("PausaSolicitada", 1, 29, true)]
    [InlineData("PorIncumplimientoORevision", 1, 30, true)]
    [InlineData("PausaSolicitada", 1, 0, false)]
    public async Task Solo_excluye_pausa_completa_y_aplaza_si_faltan_fechas(string tipo, int inicio, int fin, bool alerta)
    {
        var calendario = Substitute.For<IIntervaloAcademico>();
        var repo = Substitute.For<IAlertasDeReporte>();
        var reloj = Substitute.For<IReloj>();
        var programas = Substitute.For<IConfiguracionDelPrograma>();
        reloj.Ahora.Returns(new DateTimeOffset(2026, 7, 1, 12, 0, 0, TimeSpan.Zero));
        var c = new CandidatoDeReporte(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            tipo, new DateTimeOffset(2026, 6, inicio, 12, 0, 0, TimeSpan.Zero), fin == 0 ? null : new DateOnly(2026, 6, fin));
        if (fin != 0) calendario.Obtener(c.PeriodoId, default).Returns(new IntervaloAcademico(new(2026,6,1), new(2026,6,30)));
        programas.Obtener(c.ProgramaId, c.UniversidadId, default).Returns(Task.FromResult(
            (Ascenso.GestionDeBecas.Domain.Comun.Result<ConfiguracionAcademica>)new ConfiguracionAcademica(0,20,[],Guid.NewGuid())));
        var proceso = new AlertarReportesNoEntregados(calendario, programas, repo, reloj, TimeZoneInfo.Utc, new());
        await proceso.Procesar(c, default);
        await repo.Received( alerta ? 1 : 0 ).Registrar(c, new DateOnly(2026,7,1), reloj.Ahora, 7, Arg.Any<ConfiguracionAcademica>(), default);
        if (fin == 0) await repo.Received().Incidencia(c, "IntervaloAcademico", reloj.Ahora, default);
    }
}

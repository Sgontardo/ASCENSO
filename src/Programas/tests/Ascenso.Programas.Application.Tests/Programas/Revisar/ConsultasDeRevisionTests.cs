using Ascenso.Programas.Application.Programas.Revisar;
using static Ascenso.Programas.Application.Tests.Programas.Configurar.ConfigurarDePrueba;
using static Ascenso.Programas.Application.Tests.Programas.Revisar.RevisarDePrueba;

namespace Ascenso.Programas.Application.Tests.Programas.Revisar;

/// <summary>
/// HU-28 tarea 3.2: bandeja de pendientes, resumen de revisión y PuedePublicarCiclos (CA-28.4 / FA-3).
/// </summary>
public class ConsultasDeRevisionTests
{
    // ── Bandeja ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Bandeja_DelEnvioMasAntiguoAlMasReciente()
    {
        var reciente = await ProgramaPendienteAsync(enviadoEn: Ahora.AddDays(2));
        var antiguo = await ProgramaPendienteAsync(enviadoEn: Ahora);
        var medio = await ProgramaPendienteAsync(enviadoEn: Ahora.AddDays(1));
        var repo = RepositorioCon();
        repo.ObtenerPendientesDeAprobacionAsync(Arg.Any<CancellationToken>()).Returns([reciente, antiguo, medio]);

        var r = await new ObtenerProgramasPendientesDeAprobacionHandler(repo)
            .Handle(new ObtenerProgramasPendientesDeAprobacionQuery(), CancellationToken.None);

        r.Valor.Select(p => p.ProgramaId).Should().Equal(antiguo.Id, medio.Id, reciente.Id);
        r.Valor[0].Nombre.Should().Be("Beca Excelencia");
        r.Valor[0].EnviadoAAprobacionEn.Should().Be(Ahora);
        r.Valor[0].VersionDeRevision.Should().Be(antiguo.VersionDeRevision);
        r.Valor[0].PresupuestoTotal.Should().Be(50_000m);
        r.Valor[0].CoordinadorId.Should().Be(CoordinadorId);
    }

    [Fact]
    public async Task Bandeja_SoloIncluyeProgramasPendientes()
    {
        // El puerto filtra por estado; el handler además descarta cualquier otro estado por seguridad.
        var pendiente = await ProgramaPendienteAsync();
        var enConfiguracion = Programa();
        var repo = RepositorioCon();
        repo.ObtenerPendientesDeAprobacionAsync(Arg.Any<CancellationToken>()).Returns([pendiente, enConfiguracion]);

        var r = await new ObtenerProgramasPendientesDeAprobacionHandler(repo)
            .Handle(new ObtenerProgramasPendientesDeAprobacionQuery(), CancellationToken.None);

        r.Valor.Should().ContainSingle().Which.ProgramaId.Should().Be(pendiente.Id);
    }

    [Fact]
    public async Task Bandeja_Vacia()
    {
        var repo = RepositorioCon();
        repo.ObtenerPendientesDeAprobacionAsync(Arg.Any<CancellationToken>()).Returns(Array.Empty<ProgramaDeBeca>());

        var r = await new ObtenerProgramasPendientesDeAprobacionHandler(repo)
            .Handle(new ObtenerProgramasPendientesDeAprobacionQuery(), CancellationToken.None);

        r.Valor.Should().BeEmpty();
    }

    // ── Resumen ───────────────────────────────────────────────────────────────

    [Fact]
    public async Task Resumen_Completo_ConVersionAportesConfiguracionEHistorial()
    {
        var programa = await ProgramaPendienteAsync();
        programa.Devolver(DireccionId, programa.VersionDeRevision, Observaciones.Crear("Falta Derecho").Valor, Despues);
        programa.EnviarAAprobacion(CoordinadorId, Despues);
        programa.LimpiarEventos();

        var r = await new ObtenerResumenDeRevisionHandler(RepositorioCon(programa))
            .Handle(new ObtenerResumenDeRevisionQuery(programa.Id), CancellationToken.None);

        var resumen = r.Valor;
        resumen.ProgramaId.Should().Be(programa.Id);
        resumen.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
        resumen.TipoCobertura.Should().Be(TipoCobertura.Total);
        resumen.Cupo.Should().Be(10);
        resumen.DuracionPeriodos.Should().Be(4);
        resumen.CoordinadorId.Should().Be(CoordinadorId);
        resumen.PresupuestoTotal.Should().Be(50_000m);
        var aporte = resumen.Aportes.Should().ContainSingle().Subject;
        aporte.Monto.Should().Be(50_000m);
        aporte.DonanteId.Should().Be(programa.Aportes.Single().DonanteId);
        aporte.FechaRegistro.Should().Be(Ahora);
        resumen.Configuracion.Universidades.Should().ContainSingle().Which.CarreraIds.Should().HaveCount(2);
        resumen.Configuracion.Condiciones.Should().ContainSingle();
        resumen.Configuracion.Renovacion.Should().NotBeNull();
        resumen.Configuracion.Plazos.Should().NotBeNull();
        resumen.VersionDeRevision.Should().Be(programa.VersionDeRevision);
        resumen.EnviadoAAprobacionEn.Should().Be(Despues);
        resumen.UltimasObservaciones.Should().Be("Falta Derecho");
        var decision = resumen.Historial.Should().ContainSingle().Subject;
        decision.Tipo.Should().Be(TipoDeDecision.Devuelto);
        decision.DecisorId.Should().Be(DireccionId);
        decision.Fecha.Should().Be(Despues);
        decision.VersionRevisada.Should().Be(programa.HistorialDeRevisiones.Single().VersionRevisada);
        decision.Texto.Should().Be("Falta Derecho");
    }

    [Fact]
    public async Task Resumen_CoberturaParcialYMontoFijo_SeDetallan()
    {
        var parcial = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Parcial").Valor, null, Guid.NewGuid(),
            Cobertura.Parcial(50).Valor, Cupo.Crear(5).Valor, DuracionEnPeriodos.Crear(2).Valor, false, false, CoordinadorId,
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor)], Ahora).Valor;
        var fijo = ProgramaDeBeca.Registrar(NombrePrograma.Crear("Beca Fija").Valor, null, Guid.NewGuid(),
            Cobertura.MontoFijo(Dinero.Crear(300m).Valor).Valor, Cupo.Crear(5).Valor, DuracionEnPeriodos.Crear(2).Valor, false, false, CoordinadorId,
            [new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor)], Ahora).Valor;
        var handler = new ObtenerResumenDeRevisionHandler(RepositorioCon(parcial, fijo));

        var rParcial = await handler.Handle(new ObtenerResumenDeRevisionQuery(parcial.Id), CancellationToken.None);
        var rFijo = await handler.Handle(new ObtenerResumenDeRevisionQuery(fijo.Id), CancellationToken.None);

        rParcial.Valor.PorcentajeCobertura.Should().Be(50);
        rParcial.Valor.MontoFijoPorPeriodo.Should().BeNull();
        rFijo.Valor.MontoFijoPorPeriodo.Should().Be(300m);
        rFijo.Valor.PorcentajeCobertura.Should().BeNull();
    }

    [Fact]
    public async Task Resumen_ProgramaInexistente_NoEncontrado()
    {
        var r = await new ObtenerResumenDeRevisionHandler(RepositorioCon())
            .Handle(new ObtenerResumenDeRevisionQuery(Guid.NewGuid()), CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.NoEncontrado);
    }

    // ── CA-28.4 / FA-3: PuedePublicarCiclos ───────────────────────────────────

    [Fact]
    public async Task PuedePublicarCiclos_CA284_EnConfiguracionYPendiente_No_Vigente_Si()
    {
        var enConfiguracion = Programa();
        var pendiente = await ProgramaPendienteAsync();
        var vigente = await ProgramaPendienteAsync();
        vigente.Aprobar(DireccionId, vigente.VersionDeRevision, null, Despues);
        var handler = new ConsultarSiPuedePublicarCiclosHandler(RepositorioCon(enConfiguracion, pendiente, vigente));

        async Task<PuedePublicarCiclosDto> Consultar(ProgramaDeBeca p)
            => (await handler.Handle(new ConsultarSiPuedePublicarCiclosQuery(p.Id), CancellationToken.None)).Valor;

        (await Consultar(enConfiguracion)).PuedePublicarCiclos.Should().BeFalse();
        (await Consultar(pendiente)).PuedePublicarCiclos.Should().BeFalse();
        var dtoVigente = await Consultar(vigente);
        dtoVigente.PuedePublicarCiclos.Should().BeTrue();
        dtoVigente.Estado.Should().Be(EstadoPrograma.Vigente);
        dtoVigente.ProgramaId.Should().Be(vigente.Id);
    }

    [Fact]
    public async Task PuedePublicarCiclos_ProgramaInexistente_NoEncontrado()
    {
        var r = await new ConsultarSiPuedePublicarCiclosHandler(RepositorioCon())
            .Handle(new ConsultarSiPuedePublicarCiclosQuery(Guid.NewGuid()), CancellationToken.None);

        r.Error.Should().Be(ProgramaErrors.NoEncontrado);
    }
}

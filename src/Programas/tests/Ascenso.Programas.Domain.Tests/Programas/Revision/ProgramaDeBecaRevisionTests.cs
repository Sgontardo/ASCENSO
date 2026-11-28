using static Ascenso.Programas.Domain.Tests.Programas.Configuraciones.ConfiguracionDePrueba;

namespace Ascenso.Programas.Domain.Tests.Programas.Revisiones;

/// <summary>
/// HU-28 tarea 2.5: aprobar, devolver, versión revisada e historial en <see cref="ProgramaDeBeca"/>.
/// Cubre CA-28.1, CA-28.2, CA-28.4, la máquina de estados y RN-03 (historial).
/// </summary>
public class ProgramaDeBecaRevisionTests
{
    private static readonly Guid Direccion = Guid.NewGuid();
    private static readonly DateTimeOffset Despues = Ahora.AddDays(2);

    private static ProgramaDeBeca ProgramaPendiente()
    {
        var programa = Programa();
        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);
        programa.EnviarAAprobacion(CoordinadorId, Ahora);
        programa.LimpiarEventos();
        return programa;
    }

    private static Observaciones Obs(string texto = "Falta la carrera de Derecho") => Observaciones.Crear(texto).Valor;

    // ── CA-28.1: aprobación ───────────────────────────────────────────────────

    [Fact]
    public void Aprobar_CA281_PendienteQuedaVigente()
    {
        var programa = ProgramaPendiente();

        var r = programa.Aprobar(Direccion, programa.VersionDeRevision, null, Despues);

        r.EsExito.Should().BeTrue();
        programa.Estado.Should().Be(EstadoPrograma.Vigente);
        programa.PuedePublicarCiclos.Should().BeTrue();
    }

    [Fact]
    public void Aprobar_CA281_RegistraProgramaDeBecaAprobado()
    {
        var programa = ProgramaPendiente();
        var version = programa.VersionDeRevision;

        programa.Aprobar(Direccion, version, "Todo en orden", Despues);

        var evento = programa.EventosDominio.Should().ContainSingle()
            .Which.Should().BeOfType<ProgramaDeBecaAprobado>().Subject;
        evento.ProgramaId.Should().Be(programa.Id);
        evento.DecisorId.Should().Be(Direccion);
        evento.CoordinadorId.Should().Be(CoordinadorId);
        evento.VersionRevisada.Should().Be(version);
        evento.Comentario.Should().Be("Todo en orden");
        evento.OcurridoEn.Should().Be(Despues);
    }

    [Fact]
    public void Aprobar_AgregaLaDecisionAlHistorialYSubeLaVersion()
    {
        var programa = ProgramaPendiente();
        var version = programa.VersionDeRevision;

        programa.Aprobar(Direccion, version, "  ", Despues);

        programa.HistorialDeRevisiones.Should().ContainSingle()
            .Which.Should().Be(new DecisionDeRevision(TipoDeDecision.Aprobado, Direccion, Despues, version, null));
        programa.VersionDeRevision.Should().Be(version + 1);
    }

    [Fact]
    public void Aprobar_ComentarioDeMasDe2000Caracteres_EsFalloSinCambios()
    {
        var programa = ProgramaPendiente();

        var r = programa.Aprobar(Direccion, programa.VersionDeRevision, new string('x', 2_001), Despues);

        r.Error.Should().Be(RevisionErrors.ComentarioDemasiadoLargo);
        programa.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
        programa.EventosDominio.Should().BeEmpty();
    }

    // ── CA-28.2: devolución ───────────────────────────────────────────────────

    [Fact]
    public void Devolver_CA282_QuedaEnConfiguracionConLasObservaciones()
    {
        var programa = ProgramaPendiente();
        var version = programa.VersionDeRevision;

        var r = programa.Devolver(Direccion, version, Obs(), Despues);

        r.EsExito.Should().BeTrue();
        programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        programa.UltimasObservaciones!.Valor.Should().Be("Falta la carrera de Derecho");
        programa.HistorialDeRevisiones.Should().ContainSingle()
            .Which.Should().Be(new DecisionDeRevision(TipoDeDecision.Devuelto, Direccion, Despues, version, "Falta la carrera de Derecho"));
    }

    [Fact]
    public void Devolver_CA282_RegistraProgramaDeBecaDevueltoConObservaciones()
    {
        var programa = ProgramaPendiente();

        programa.Devolver(Direccion, programa.VersionDeRevision, Obs(), Despues);

        var evento = programa.EventosDominio.Should().ContainSingle()
            .Which.Should().BeOfType<ProgramaDeBecaDevuelto>().Subject;
        evento.Observaciones.Should().Be("Falta la carrera de Derecho");
        evento.CoordinadorId.Should().Be(CoordinadorId);
        evento.DecisorId.Should().Be(Direccion);
    }

    [Fact]
    public void Devolver_SinObservaciones_LanzaExcepcion()
    {
        var programa = ProgramaPendiente();

        var accion = () => programa.Devolver(Direccion, programa.VersionDeRevision, null!, Despues);

        accion.Should().Throw<ArgumentNullException>();
    }

    [Fact]
    public void CorregirYReenviar_TrasUnaDevolucion_VuelveAPendienteYSePuedeAprobar()
    {
        var programa = ProgramaPendiente();
        programa.Devolver(Direccion, programa.VersionDeRevision, Obs(), Despues);

        programa.GuardarConfiguracion(Configuracion(BorradorCompleto(plazos: Plazos(respuesta: 15))), CoordinadorId, Despues);
        programa.EnviarAAprobacion(CoordinadorId, Despues).EsExito.Should().BeTrue();
        programa.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);

        programa.Aprobar(Direccion, programa.VersionDeRevision, null, Despues).EsExito.Should().BeTrue();
        programa.Estado.Should().Be(EstadoPrograma.Vigente);
    }

    [Fact]
    public void Historial_DosDevolucionesYUnaAprobacion_EnOrden()
    {
        var programa = ProgramaPendiente();

        programa.Devolver(Direccion, programa.VersionDeRevision, Obs("Primera"), Despues);
        programa.EnviarAAprobacion(CoordinadorId, Despues);
        programa.Devolver(Direccion, programa.VersionDeRevision, Obs("Segunda"), Despues.AddDays(1));
        programa.EnviarAAprobacion(CoordinadorId, Despues.AddDays(1));
        programa.Aprobar(Direccion, programa.VersionDeRevision, null, Despues.AddDays(2));

        programa.HistorialDeRevisiones.Select(d => (d.Tipo, d.Texto)).Should().Equal(
            (TipoDeDecision.Devuelto, "Primera"),
            (TipoDeDecision.Devuelto, "Segunda"),
            (TipoDeDecision.Aprobado, (string?)null));
        programa.UltimasObservaciones!.Valor.Should().Be("Segunda");
    }

    // ── Máquina de estados: decisiones fuera de Pendiente de aprobación ───────

    [Fact]
    public void Aprobar_ProgramaEnConfiguracion_EsFalloEInformaElEstado()
    {
        var programa = Programa();

        var r = programa.Aprobar(Direccion, programa.VersionDeRevision, null, Despues);

        r.Error.Codigo.Should().Be(RevisionErrors.CodigoNoEstaPendiente);
        r.Error.Descripcion.Should().Contain("EnConfiguracion");
        programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        programa.HistorialDeRevisiones.Should().BeEmpty();
        programa.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void Devolver_ProgramaYaAprobado_EsFalloEInformaVigente()
    {
        var programa = ProgramaPendiente();
        programa.Aprobar(Direccion, programa.VersionDeRevision, null, Despues);
        programa.LimpiarEventos();

        var r = programa.Devolver(Guid.NewGuid(), programa.VersionDeRevision, Obs(), Despues);

        r.Error.Codigo.Should().Be(RevisionErrors.CodigoNoEstaPendiente);
        r.Error.Descripcion.Should().Contain("Vigente");
        programa.Estado.Should().Be(EstadoPrograma.Vigente);
        programa.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void Aprobar_DecisionRepetida_EsFallo()
    {
        var programa = ProgramaPendiente();
        programa.Aprobar(Direccion, programa.VersionDeRevision, null, Despues);

        programa.Aprobar(Direccion, programa.VersionDeRevision, null, Despues).Error.Codigo
            .Should().Be(RevisionErrors.CodigoNoEstaPendiente);
        programa.HistorialDeRevisiones.Should().HaveCount(1);
    }

    // ── Versión revisada ──────────────────────────────────────────────────────

    [Fact]
    public void Aprobar_VersionDesactualizada_EsFalloSinCambios()
    {
        var programa = ProgramaPendiente();
        var revisada = programa.VersionDeRevision;
        programa.AgregarAporte(new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor), Despues);

        var r = programa.Aprobar(Direccion, revisada, null, Despues);

        r.Error.Codigo.Should().Be(RevisionErrors.CodigoVersionDesactualizada);
        programa.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
    }

    [Fact]
    public void Devolver_VersionDesactualizada_EsFallo()
    {
        var programa = ProgramaPendiente();

        programa.Devolver(Direccion, programa.VersionDeRevision - 1, Obs(), Despues).Error.Codigo
            .Should().Be(RevisionErrors.CodigoVersionDesactualizada);
    }

    [Fact]
    public void Version_LaVersionSeVerificaAntesQueElEstado()
    {
        // Si alguien decidió primero, la segunda decisión ve una versión vieja: "recargar" (design, decisión 2).
        var programa = ProgramaPendiente();
        var revisada = programa.VersionDeRevision;
        programa.Aprobar(Direccion, revisada, null, Despues);

        programa.Devolver(Guid.NewGuid(), revisada, Obs(), Despues).Error.Codigo
            .Should().Be(RevisionErrors.CodigoVersionDesactualizada);
    }

    [Fact]
    public void Version_NaceEn1YSubeConCadaCambioDelAgregado()
    {
        var programa = Programa();
        programa.VersionDeRevision.Should().Be(1);

        programa.Modificar(programa.Nombre, "Nueva descripción", programa.Cobertura, programa.Cupo, programa.Duracion, false, true, Ahora);
        programa.VersionDeRevision.Should().Be(2);

        programa.AsignarCoordinador(Guid.NewGuid(), Ahora);
        programa.VersionDeRevision.Should().Be(3);

        programa.AgregarAporte(new NuevoAporte(Guid.NewGuid(), Dinero.Crear(1_000m).Valor), Ahora);
        programa.VersionDeRevision.Should().Be(4);

        programa.AumentarCupo(Cupo.Crear(20).Valor);
        programa.VersionDeRevision.Should().Be(5);

        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);
        programa.VersionDeRevision.Should().Be(6);

        programa.EnviarAAprobacion(CoordinadorId, Ahora);
        programa.VersionDeRevision.Should().Be(7);
    }

    [Fact]
    public void Version_NoSubeSiElCambioSeRechaza()
    {
        var programa = Programa();

        programa.AumentarCupo(Cupo.Crear(5).Valor);              // menor que 10: se rechaza
        programa.AsignarCoordinador(CoordinadorId, Ahora);       // mismo Coordinador: sin cambio
        programa.EnviarAAprobacion(CoordinadorId, Ahora);        // sin configuración: se rechaza

        programa.VersionDeRevision.Should().Be(1);
    }

    // ── Envío a aprobación y bandeja ──────────────────────────────────────────

    [Fact]
    public void EnviarAAprobacion_FijaLaFechaDeEnvio()
    {
        var programa = Programa();
        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);

        programa.EnviarAAprobacion(CoordinadorId, Despues);

        programa.EnviadoAAprobacionEn.Should().Be(Despues);
    }

    [Fact]
    public void ProgramaRecienRegistrado_SinEnvioNiObservacionesNiHistorial()
    {
        var programa = Programa();

        programa.EnviadoAAprobacionEn.Should().BeNull();
        programa.UltimasObservaciones.Should().BeNull();
        programa.HistorialDeRevisiones.Should().BeEmpty();
        programa.PuedePublicarCiclos.Should().BeFalse();
    }

    // ── CA-28.4: sin ciclos antes de aprobar ──────────────────────────────────

    [Fact]
    public void PuedePublicarCiclos_CA284_SoloVigente()
    {
        var programa = Programa();
        programa.PuedePublicarCiclos.Should().BeFalse();

        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);
        programa.EnviarAAprobacion(CoordinadorId, Ahora);
        programa.PuedePublicarCiclos.Should().BeFalse();

        programa.Aprobar(Direccion, programa.VersionDeRevision, null, Despues);
        programa.PuedePublicarCiclos.Should().BeTrue();
    }

    // ── HU-27 no cambia ───────────────────────────────────────────────────────

    [Fact]
    public void GuardarConfiguracion_TrasAprobar_SigueRechazandoConProgramaVigente()
    {
        var programa = ProgramaPendiente();
        programa.Aprobar(Direccion, programa.VersionDeRevision, null, Despues);

        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Despues).Error
            .Should().Be(ConfiguracionErrors.ProgramaVigente);
    }
}

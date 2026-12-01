using static Ascenso.Programas.Domain.Tests.Programas.Configuraciones.ConfiguracionDePrueba;

namespace Ascenso.Programas.Domain.Tests.Programas.Configuraciones;

/// <summary>
/// Tarea 2.7 (HU-27): guardar y enviar la configuración desde el agregado <see cref="ProgramaDeBeca"/>.
/// Cubre CA-27.1, CA-27.5, FA-1, FA-2, FA-6 e INV-PRG-08.
/// </summary>
public class ProgramaDeBecaConfiguracionTests
{
    // ── FA-1: guardar sin enviar ──────────────────────────────────────────────

    [Fact]
    public void GuardarConfiguracion_FA1_Incompleta_SeGuardaYSigueEnConfiguracion()
    {
        var programa = Programa();
        var incompleta = Configuracion(BorradorCompleto(universidades: [UniversidadSinCarreras()], condiciones: []));

        var r = programa.GuardarConfiguracion(incompleta, CoordinadorId, Ahora);

        r.EsExito.Should().BeTrue();
        programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        programa.Configuracion.Should().BeSameAs(incompleta);
    }

    [Fact]
    public void GuardarConfiguracion_FA1_RegistraConfiguracionDeProgramaGuardada()
    {
        var programa = Programa();

        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);

        var evento = programa.EventosDominio.Should().ContainSingle()
            .Which.Should().BeOfType<ConfiguracionDeProgramaGuardada>().Subject;
        evento.ProgramaId.Should().Be(programa.Id);
        evento.ActorId.Should().Be(CoordinadorId);
        evento.ApartadosModificados.Should().Contain(["Universidades", "Condiciones"]);
        evento.OcurridoEn.Should().Be(Ahora);
    }

    [Fact]
    public void GuardarConfiguracion_SoloCambianLosPlazos_ElEventoResumeEseApartado()
    {
        var programa = Programa();
        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);
        programa.LimpiarEventos();

        programa.GuardarConfiguracion(Configuracion(BorradorCompleto(plazos: Plazos(respuesta: 25))), CoordinadorId, Ahora);

        programa.EventosDominio.OfType<ConfiguracionDeProgramaGuardada>().Single()
            .ApartadosModificados.Should().Equal("Plazos");
    }

    [Fact]
    public void GuardarConfiguracion_SinParametro_LanzaExcepcion()
    {
        var programa = Programa();

        var accion = () => programa.GuardarConfiguracion(null!, CoordinadorId, Ahora);

        accion.Should().Throw<ArgumentNullException>();
    }

    // ── CA-27.1: envío con configuración completa ─────────────────────────────

    [Fact]
    public void EnviarAAprobacion_CA271_Completa_QuedaPendienteDeAprobacion()
    {
        var programa = Programa();
        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);
        programa.LimpiarEventos();

        var r = programa.EnviarAAprobacion(CoordinadorId, Ahora);

        r.EsExito.Should().BeTrue();
        programa.Estado.Should().Be(EstadoPrograma.PendienteDeAprobacion);
        var evento = programa.EventosDominio.Should().ContainSingle()
            .Which.Should().BeOfType<ConfiguracionDeProgramaEnviada>().Subject;
        evento.ProgramaId.Should().Be(programa.Id);
        evento.ActorId.Should().Be(CoordinadorId);
    }

    [Fact]
    public void EnviarAAprobacion_CA275_SinCompromisoExigido_EsValidoSinDiasNiTexto()
    {
        var programa = Programa(exigeCompromiso: false);
        programa.GuardarConfiguracion(
            Configuracion(BorradorCompleto(plazos: Plazos(compromiso: null), texto: null), exigeCompromiso: false),
            CoordinadorId, Ahora);

        var r = programa.EnviarAAprobacion(CoordinadorId, Ahora);

        r.EsExito.Should().BeTrue();
    }

    // ── INV-PRG-08: solo con la configuración completa ────────────────────────

    [Fact]
    public void EnviarAAprobacion_SinConfiguracion_EsFalloYNoCambiaElEstado()
    {
        var programa = Programa();

        var r = programa.EnviarAAprobacion(CoordinadorId, Ahora);

        r.EsFallo.Should().BeTrue();
        r.Error.Codigo.Should().Be(ConfiguracionErrors.CodigoIncompleta);
        programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
        programa.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void EnviarAAprobacion_FA2_UniversidadSinCarreras_EsFalloYSenalaLaUniversidad()
    {
        var programa = Programa();
        programa.GuardarConfiguracion(
            Configuracion(BorradorCompleto(universidades: [UniversidadSinCarreras(UniversidadB)])), CoordinadorId, Ahora);

        var r = programa.EnviarAAprobacion(CoordinadorId, Ahora);

        r.Error.Codigo.Should().Be(ConfiguracionErrors.CodigoIncompleta);
        r.Error.Descripcion.Should().Contain(UniversidadB.ToString());
        programa.Estado.Should().Be(EstadoPrograma.EnConfiguracion);
    }

    [Fact]
    public void VerificarCompletitud_DevuelveTodosLosFaltantesParaLaRespuesta()
    {
        var programa = Programa();
        programa.GuardarConfiguracion(
            Configuracion(BorradorCompleto(
                universidades: [UniversidadSinCarreras()],
                condiciones: [PromedioMinimo(), ReporteFirmado(consecuencia: null)],
                plazos: Plazos(respuesta: 0))),
            CoordinadorId, Ahora);

        programa.VerificarCompletitud().Faltantes.Should().HaveCount(3);
    }

    [Fact]
    public void EnviarAAprobacion_ElCompromisoSeEvaluaConElValorActualDelPrograma()
    {
        // La configuración se guardó sin compromiso; luego la Dirección exige compromiso (HU-26 FA-5)
        var programa = Programa(exigeCompromiso: false);
        programa.GuardarConfiguracion(
            Configuracion(BorradorCompleto(plazos: Plazos(compromiso: null), texto: null), exigeCompromiso: false),
            CoordinadorId, Ahora);
        programa.Modificar(programa.Nombre, null, programa.Cobertura, programa.Cupo, programa.Duracion,
            permiteAcumulacion: false, exigeCompromiso: true, Ahora);

        var r = programa.EnviarAAprobacion(CoordinadorId, Ahora);

        r.EsFallo.Should().BeTrue();
        programa.VerificarCompletitud().Faltantes.Select(f => f.Codigo)
            .Should().OnlyContain(c => c == ConfiguracionErrors.CodigoCompromisoIncompleto);
    }

    // ── Estado del programa: solo En configuración ────────────────────────────

    [Fact]
    public void GuardarConfiguracion_PendienteDeAprobacion_EsFallo()
    {
        var programa = Programa();
        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);
        programa.EnviarAAprobacion(CoordinadorId, Ahora);
        programa.LimpiarEventos();

        var r = programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);

        r.Error.Should().Be(ConfiguracionErrors.ProgramaNoEditable);
        programa.EventosDominio.Should().BeEmpty();
    }

    [Fact]
    public void EnviarAAprobacion_PendienteDeAprobacion_EsFallo()
    {
        var programa = Programa();
        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);
        programa.EnviarAAprobacion(CoordinadorId, Ahora);

        var r = programa.EnviarAAprobacion(CoordinadorId, Ahora);

        r.Error.Should().Be(ConfiguracionErrors.ProgramaNoEditable);
    }

    [Fact]
    public void GuardarConfiguracion_FA6_ProgramaVigente_EsFalloConMensajeDeNuevaConfiguracion()
    {
        var programa = Programa();
        var original = Configuracion();
        programa.GuardarConfiguracion(original, CoordinadorId, Ahora);
        ForzarEstado(programa, EstadoPrograma.Vigente);

        var r = programa.GuardarConfiguracion(Configuracion(BorradorCompleto(plazos: Plazos(respuesta: 30))), CoordinadorId, Ahora);

        r.Error.Should().Be(ConfiguracionErrors.ProgramaVigente);
        r.Error.Descripcion.Should().Contain("siguiente ciclo");
        programa.Configuracion.Should().BeSameAs(original);
    }

    [Fact]
    public void EnviarAAprobacion_FA6_ProgramaVigente_EsFallo()
    {
        var programa = Programa();
        programa.GuardarConfiguracion(Configuracion(), CoordinadorId, Ahora);
        ForzarEstado(programa, EstadoPrograma.Vigente);

        var r = programa.EnviarAAprobacion(CoordinadorId, Ahora);

        r.Error.Should().Be(ConfiguracionErrors.ProgramaVigente);
        programa.Estado.Should().Be(EstadoPrograma.Vigente);
    }

    // ── Responsable (insumo de CA-27.6) ───────────────────────────────────────

    [Fact]
    public void EsResponsable_CoordinadorAsignado_EsVerdadero()
    {
        Programa().EsResponsable(CoordinadorId).Should().BeTrue();
    }

    [Fact]
    public void EsResponsable_OtroCoordinador_EsFalso()
    {
        Programa().EsResponsable(Guid.NewGuid()).Should().BeFalse();
    }

    [Fact]
    public void EsResponsable_TrasCambiarElCoordinador_ElAnteriorYaNoEsResponsable()
    {
        var programa = Programa();
        var nuevo = Guid.NewGuid();

        programa.AsignarCoordinador(nuevo, Ahora);

        programa.EsResponsable(CoordinadorId).Should().BeFalse();
        programa.EsResponsable(nuevo).Should().BeTrue();
    }

    // ── No romper la HU-26 ────────────────────────────────────────────────────

    [Fact]
    public void Registrar_NaceSinConfiguracion()
    {
        Programa().Configuracion.Should().BeNull();
    }
}

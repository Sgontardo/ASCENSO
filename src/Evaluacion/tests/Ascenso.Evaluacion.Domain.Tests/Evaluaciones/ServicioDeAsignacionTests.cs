using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Tests.Ciclos;

namespace Ascenso.Evaluacion.Domain.Tests.Evaluaciones;

/// <summary>
/// Reglas de la asignación de evaluadores (HU-16 pasos 5 a 7, FA-1, FA-2, FA-4, FA-6; CA-16.1 a CA-16.4;
/// RN-02, RN-07, RD-07, RD-50 a RD-53).
/// </summary>
public class ServicioDeAsignacionTests
{
    private const string Licencia = "Comité reducido por licencia de un miembro";
    private readonly AsignacionDePrueba _p = new();

    // ── Evaluadores disponibles (paso 5) ──

    [Fact]
    public void SinConflictosNiAsignaciones_OfreceATodosLosActivos() =>
        _p.Disponibles().Should().BeEquivalentTo(new[] { _p.Ana.UsuarioId, _p.Luis.UsuarioId, _p.Marta.UsuarioId });

    [Fact]
    public void CA_16_4_ElMiembroConConflicto_NoApareceComoOpcion()
    {
        _p.Conflictos.Add(_p.Luis.UsuarioId);

        _p.Disponibles().Should().NotContain(_p.Luis.UsuarioId).And.HaveCount(2);
    }

    [Fact]
    public void ElMiembroInactivo_NoApareceComoOpcion()
    {
        _p.Comite.DesactivarMiembro(_p.Marta.UsuarioId, AsignacionDePrueba.Ahora);

        _p.Disponibles().Should().NotContain(_p.Marta.UsuarioId);
    }

    [Theory]
    [InlineData(EstadoEvaluacion.Asignada)]
    [InlineData(EstadoEvaluacion.Anulada)]
    public void RD_50_QuienYaTuvoUnaEvaluacionDeLaPostulacion_NoApareceComoOpcion(EstadoEvaluacion estado)
    {
        _p.Existente(_p.Ana, estado, estado == EstadoEvaluacion.Anulada ? MotivoDeAnulacion.MiembroDesactivado : null);

        _p.Disponibles().Should().NotContain(_p.Ana.UsuarioId);
    }

    [Fact]
    public void FA_4_TodosConConflictoOYaAsignados_ListaVacia()
    {
        _p.Conflictos.Add(_p.Ana.UsuarioId);
        _p.Conflictos.Add(_p.Luis.UsuarioId);
        _p.Existente(_p.Marta, EstadoEvaluacion.Asignada);

        _p.Disponibles().Should().BeEmpty();
    }

    // ── Asignar (pasos 6 y 7) ──

    [Fact]
    public void CA_16_1_DosEvaluadoresSinConflicto_CreaDosEvaluacionesAsignadas()
    {
        var resultado = _p.Asignar(null, _p.Ana, _p.Luis);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Should().HaveCount(2).And.OnlyContain(e =>
            e.Estado == EstadoEvaluacion.Asignada && e.PostulacionId == _p.Postulacion &&
            e.PostulanteId == _p.Postulante && e.CicloId == _p.Ciclo.Id && e.ProgramaId == _p.Ciclo.ProgramaId);
        resultado.Valor.Select(e => e.EvaluadorId).Should().Equal(_p.Ana.UsuarioId, _p.Luis.UsuarioId);
        resultado.Valor.SelectMany(e => e.EventosPendientes).Should().HaveCount(2)
            .And.AllBeOfType<EvaluadorAsignado>()
            .And.OnlyContain(e => ((EvaluadorAsignado)e).FechaLimite == CicloDePrueba.Limite.Valor);
        _p.Ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void CA_16_2_UnSoloEvaluadorSinJustificacion_NoSeAsigna()
    {
        var resultado = _p.Asignar(null, _p.Ana);

        resultado.Error.Should().Be(AsignacionErrors.JustificacionRequerida);
        resultado.Error.Descripcion.Should().Be("Debe justificar la excepción de evaluador único");
        _p.Ciclo.Excepciones.Should().BeEmpty();
        _p.Ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void CA_16_3_UnEvaluadorConJustificacion_AsignaYAutorizaLaExcepcion()
    {
        var resultado = _p.Asignar(Licencia, _p.Ana);

        resultado.Valor.Should().ContainSingle().Which.EvaluadorId.Should().Be(_p.Ana.UsuarioId);
        _p.Ciclo.MinimoDeEvaluacionesPara(_p.Postulacion).Should().Be(1);
        _p.Ciclo.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<ExcepcionDeEvaluadorUnicoAutorizada>()
            .Which.Justificacion.Should().Be(Licencia);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void FA_2_JustificacionVacia_NoSeAsigna(string justificacion)
    {
        _p.Asignar(justificacion, _p.Ana).Error.Should().Be(AsignacionErrors.JustificacionRequerida);

        _p.Ciclo.Excepciones.Should().BeEmpty();
    }

    [Fact]
    public void UnaValidaExistenteMasUnEvaluadorNuevo_NoPideJustificacion()
    {
        _p.Existente(_p.Ana, EstadoEvaluacion.Asignada);

        var resultado = _p.Asignar(null, _p.Luis);

        resultado.Valor.Should().ContainSingle().Which.EvaluadorId.Should().Be(_p.Luis.UsuarioId);
        _p.Ciclo.Excepciones.Should().BeEmpty();
    }

    [Fact]
    public void CompletarElMinimo_ConUnaAsignadaYUnaAnulada_MasUnEvaluador_NoPideJustificacion()
    {
        _p.Existente(_p.Ana, EstadoEvaluacion.Asignada);
        _p.Existente(_p.Luis, EstadoEvaluacion.Anulada, MotivoDeAnulacion.MiembroDesactivado);

        var resultado = _p.Asignar(null, _p.Marta);

        resultado.Valor.Should().ContainSingle().Which.EvaluadorId.Should().Be(_p.Marta.UsuarioId);
        _p.Ciclo.Excepciones.Should().BeEmpty();
    }

    [Fact]
    public void RD_07_LasAnuladasNoCuentan_ParaElMinimo()
    {
        _p.Existente(_p.Ana, EstadoEvaluacion.Anulada, MotivoDeAnulacion.MiembroDesactivado);

        _p.Asignar(null, _p.Luis).Error.Should().Be(AsignacionErrors.JustificacionRequerida);
    }

    [Fact]
    public void FA_6_EvaluadorRepetidoEnLaSeleccion_SeOmite()
    {
        var resultado = _p.Asignar(null, _p.Ana, _p.Ana, _p.Luis);

        resultado.Valor.Select(e => e.EvaluadorId).Should().Equal(_p.Ana.UsuarioId, _p.Luis.UsuarioId);
    }

    [Fact]
    public void FA_6_EvaluadorYaAsignado_SeOmite_YSeAsignaElOtro()
    {
        _p.Existente(_p.Ana, EstadoEvaluacion.Asignada);

        var resultado = _p.Asignar(null, _p.Ana, _p.Luis);

        resultado.Valor.Should().ContainSingle().Which.EvaluadorId.Should().Be(_p.Luis.UsuarioId);
    }

    [Fact]
    public void FA_6_SoloElYaAsignado_ConUnaValida_PideJustificacion_YNoCreaNada()
    {
        _p.Existente(_p.Ana, EstadoEvaluacion.Asignada);

        _p.Asignar(null, _p.Ana).Error.Should().Be(AsignacionErrors.JustificacionRequerida);
    }

    [Fact]
    public void FA_6_SoloYaAsignados_ConElMinimoCubierto_EsExitoSinEvaluacionesNuevas()
    {
        _p.Existente(_p.Ana, EstadoEvaluacion.Asignada);
        _p.Existente(_p.Luis, EstadoEvaluacion.Asignada);

        _p.Asignar(null, _p.Ana).Valor.Should().BeEmpty();
    }

    [Fact]
    public void RD_50_QuienTuvoUnaEvaluacionAnulada_SeOmite()
    {
        _p.Existente(_p.Ana, EstadoEvaluacion.Anulada, MotivoDeAnulacion.MiembroDesactivado);

        var resultado = _p.Asignar(null, _p.Ana, _p.Luis, _p.Marta);

        resultado.Valor.Select(e => e.EvaluadorId).Should().Equal(_p.Luis.UsuarioId, _p.Marta.UsuarioId);
    }

    [Fact]
    public void SinEvaluadoresElegidos_SeRechaza() =>
        _p.AsignarIds(Licencia).Error.Should().Be(AsignacionErrors.SinEvaluadores);

    [Fact]
    public void TodosOmitidos_YLaPostulacionSinValidas_SeRechaza()
    {
        _p.Existente(_p.Ana, EstadoEvaluacion.Anulada, MotivoDeAnulacion.MiembroDesactivado);

        _p.Asignar(Licencia, _p.Ana).Error.Should().Be(AsignacionErrors.SinEvaluadores);
    }

    [Fact]
    public void RD_51_EvaluadorConConflicto_SeRechaza()
    {
        _p.Conflictos.Add(_p.Luis.UsuarioId);

        var resultado = _p.Asignar(null, _p.Ana, _p.Luis);

        resultado.Error.Codigo.Should().Be(AsignacionErrors.CodigoEvaluadorNoDisponible);
        resultado.Error.Descripcion.Should().Contain(_p.Luis.UsuarioId.ToString());
    }

    [Fact]
    public void RD_51_EvaluadorInactivo_SeRechaza()
    {
        _p.Comite.DesactivarMiembro(_p.Luis.UsuarioId, AsignacionDePrueba.Ahora);

        _p.Asignar(null, _p.Ana, _p.Luis).Error.Codigo.Should().Be(AsignacionErrors.CodigoEvaluadorNoDisponible);
    }

    [Fact]
    public void RD_51_QuienNoEsMiembroDelComite_SeRechaza() =>
        _p.AsignarIds(null, _p.Ana.UsuarioId, UsuarioId.Nuevo())
            .Error.Codigo.Should().Be(AsignacionErrors.CodigoEvaluadorNoDisponible);

    [Fact]
    public void RD_53_ConLaExcepcionYaAutorizada_NoPideJustificacion_NiRegistraOtra()
    {
        _p.Ciclo.AutorizarEvaluadorUnico(_p.Postulacion, Justificacion.Crear(Licencia).Valor, _p.Coordinador,
            AsignacionDePrueba.Ahora);
        _p.Ciclo.LimpiarEventos();
        _p.Existente(_p.Ana, EstadoEvaluacion.Anulada, MotivoDeAnulacion.Conflicto);

        var resultado = _p.Asignar(null, _p.Luis);

        resultado.Valor.Should().ContainSingle();
        _p.Ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_53_JustificacionConDosEvaluadores_SeIgnora()
    {
        _p.Asignar(Licencia, _p.Ana, _p.Luis).Valor.Should().HaveCount(2);

        _p.Ciclo.Excepciones.Should().BeEmpty();
        _p.Ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void ConElPeriodoSinAbrir_SeRechaza()
    {
        var p = new AsignacionDePrueba();
        var ciclo = CicloDePrueba.ConRubricaVigente();

        var resultado = p.Servicio.Asignar(
            new SolicitudDeAsignacion(p.Postulacion, p.Postulante, new[] { p.Ana.UsuarioId, p.Luis.UsuarioId }, null),
            p.Comite, ciclo, p.Existentes, p.Conflictos, p.Coordinador, AsignacionDePrueba.Ahora);

        resultado.Error.Should().Be(CicloErrors.RubricaNoVigente);
    }

    [Fact]
    public void ConElPeriodoCerrado_SeRechaza()
    {
        _p.Ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, _p.Coordinador, AsignacionDePrueba.Ahora.AddDays(16))
            .EsExito.Should().BeTrue();

        _p.Asignar(null, _p.Ana, _p.Luis).Error.Should().Be(CicloErrors.PeriodoDeRevisionCerrado);
    }
}

using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Ciclos;

/// <summary>
/// El ciclo ante la asignación de evaluadores (HU-16): periodo de revisión y fecha límite (paso 2, CA-16.5, FA-5,
/// RD-47, RD-55) y excepción de evaluador único (FA-1, RD-53, RN-07).
/// </summary>
public class AsignacionEnElCicloTests
{
    private static readonly PostulacionId Postulacion = PostulacionId.Nuevo();
    private static readonly UsuarioId Coordinador = UsuarioId.Nuevo();
    private static readonly Justificacion Licencia =
        Justificacion.Crear("Comité reducido por licencia de un miembro").Valor;

    [Fact]
    public void CicloNuevo_EsPrimeraAsignacion_ConPeriodoNoIniciado()
    {
        var ciclo = ConRubricaVigente();

        ciclo.EsPrimeraAsignacion.Should().BeTrue();
        ciclo.RevisionAbierta.Should().BeFalse();
        ciclo.Periodo.Estado.Should().Be(EstadoPeriodo.NoIniciado);
    }

    [Fact]
    public void CA_16_5_PrimeraAsignacion_CongelaLaRubrica_YAbreElPeriodoConLaFechaLimite()
    {
        var ciclo = ConRubricaVigente();

        var resultado = ciclo.RegistrarAsignacion(Limite, Ahora);

        resultado.EsExito.Should().BeTrue();
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Congelada);
        ciclo.Periodo.Estado.Should().Be(EstadoPeriodo.Abierto);
        ciclo.Periodo.FechaLimite.Should().Be(Limite);
        ciclo.EsPrimeraAsignacion.Should().BeFalse();
        ciclo.RevisionAbierta.Should().BeTrue();
        ciclo.EventosPendientes.Should().ContainSingle().Which.Should().BeOfType<RubricaCongelada>();
    }

    [Fact]
    public void RD_47_PrimeraAsignacionSinFechaLimite_SeRechaza_YNoCambiaNada()
    {
        var ciclo = ConRubricaVigente();

        var resultado = ciclo.RegistrarAsignacion(null, Ahora);

        resultado.Error.Should().Be(CicloErrors.FechaLimiteRequerida);
        ciclo.Rubrica.Estado.Should().Be(EstadoRubrica.Vigente);
        ciclo.Periodo.Estado.Should().Be(EstadoPeriodo.NoIniciado);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void FA_5_ConLaRubricaEnBorrador_SeRechaza_AunqueTengaFecha()
    {
        var ciclo = Nuevo();

        var resultado = ciclo.RegistrarAsignacion(Limite, Ahora);

        resultado.Error.Should().Be(CicloErrors.RubricaNoVigente);
        ciclo.Periodo.Estado.Should().Be(EstadoPeriodo.NoIniciado);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void RD_47_AsignacionPosteriorConOtraFecha_NoCambiaLaFechaLimite()
    {
        var ciclo = ConRubricaCongelada();
        var otra = FechaLimite.Crear(Ahora.AddDays(30), Ahora).Valor;

        var resultado = ciclo.RegistrarAsignacion(otra, Ahora.AddHours(1));

        resultado.EsExito.Should().BeTrue();
        ciclo.Periodo.FechaLimite.Should().Be(Limite);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void AsignacionPosteriorSinFecha_SeAcepta()
    {
        var ciclo = ConRubricaCongelada();

        ciclo.RegistrarAsignacion(null, Ahora.AddHours(1)).EsExito.Should().BeTrue();

        ciclo.RevisionAbierta.Should().BeTrue();
    }

    [Fact]
    public void RD_55_ConElPeriodoDeRevisionCerrado_SeRechaza()
    {
        var ciclo = ConRubricaCongelada();
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, Coordinador, Ahora.AddDays(16)).EsExito.Should().BeTrue();
        ciclo.LimpiarEventos();

        var resultado = ciclo.RegistrarAsignacion(null, Ahora.AddDays(17));

        resultado.Error.Should().Be(CicloErrors.PeriodoDeRevisionCerrado);
        ciclo.Periodo.EstaCerrado.Should().BeTrue();
    }

    [Fact]
    public void RN_07_SinExcepcion_ElMinimoEsDos() =>
        ConRubricaCongelada().MinimoDeEvaluacionesPara(Postulacion).Should().Be(2);

    [Fact]
    public void FA_1_AutorizarEvaluadorUnico_RegistraLaExcepcion_YElMinimoPasaAUno()
    {
        var ciclo = ConRubricaCongelada();

        var resultado = ciclo.AutorizarEvaluadorUnico(Postulacion, Licencia, Coordinador, Ahora);

        resultado.EsExito.Should().BeTrue();
        ciclo.MinimoDeEvaluacionesPara(Postulacion).Should().Be(1);
        ciclo.Excepciones.Should().ContainSingle()
            .Which.Should().Be(new ExcepcionDeEvaluadorUnico(Postulacion, Licencia, Coordinador, Ahora));
        var evento = ciclo.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<ExcepcionDeEvaluadorUnicoAutorizada>().Subject;
        evento.CicloId.Should().Be(ciclo.Id);
        evento.ProgramaId.Should().Be(ciclo.ProgramaId);
        evento.PostulacionId.Should().Be(Postulacion);
        evento.Justificacion.Should().Be("Comité reducido por licencia de un miembro");
        evento.CoordinadorId.Should().Be(Coordinador);
        evento.OcurridoEn.Should().Be(Ahora);
    }

    [Fact]
    public void RD_53_SegundaAutorizacionDeLaMismaPostulacion_NoDuplicaNiRegistraOtroEvento()
    {
        var ciclo = ConRubricaCongelada();
        ciclo.AutorizarEvaluadorUnico(Postulacion, Licencia, Coordinador, Ahora);
        ciclo.LimpiarEventos();

        var otra = Justificacion.Crear("Otra razón").Valor;
        var resultado = ciclo.AutorizarEvaluadorUnico(Postulacion, otra, Coordinador, Ahora.AddHours(1));

        resultado.EsExito.Should().BeTrue();
        ciclo.Excepciones.Should().ContainSingle().Which.Justificacion.Should().Be(Licencia);
        ciclo.EventosPendientes.Should().BeEmpty();
    }

    [Fact]
    public void LaExcepcion_SoloAfectaASuPostulacion()
    {
        var ciclo = ConRubricaCongelada();

        ciclo.AutorizarEvaluadorUnico(Postulacion, Licencia, Coordinador, Ahora);

        ciclo.MinimoDeEvaluacionesPara(PostulacionId.Nuevo()).Should().Be(2);
    }
}

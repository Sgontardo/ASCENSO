using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Evaluaciones;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>Fábrica de la evaluación Asignada (HU-16 paso 7; 08-agregado-evaluacion).</summary>
public class AsignarEvaluacionTests
{
    [Fact]
    public void Asignar_CreaUnaEvaluacionAsignadaYValida_ConSusDatos()
    {
        var ciclo = CicloId.Nuevo();
        var programa = ProgramaId.Nuevo();
        var postulacion = PostulacionId.Nuevo();
        var postulante = PostulanteId.Nuevo();
        var evaluador = UsuarioId.Nuevo();

        var evaluacion = Evaluacion.Asignar(ciclo, programa, postulacion, postulante, evaluador, Limite, Ahora);

        evaluacion.Id.Valor.Should().NotBeEmpty();
        evaluacion.CicloId.Should().Be(ciclo);
        evaluacion.ProgramaId.Should().Be(programa);
        evaluacion.PostulacionId.Should().Be(postulacion);
        evaluacion.PostulanteId.Should().Be(postulante);
        evaluacion.EvaluadorId.Should().Be(evaluador);
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Asignada);
        evaluacion.EsValida.Should().BeTrue();
        evaluacion.AsignadaEn.Should().Be(Ahora);
        evaluacion.MotivoDeAnulacion.Should().BeNull();
    }

    [Fact]
    public void Asignar_RegistraEvaluadorAsignado_ConLaFechaLimite()
    {
        var evaluacion = Evaluacion.Asignar(
            CicloId.Nuevo(), ProgramaId.Nuevo(), PostulacionId.Nuevo(), PostulanteId.Nuevo(), UsuarioId.Nuevo(),
            Limite, Ahora);

        var evento = evaluacion.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<EvaluadorAsignado>().Subject;
        evento.EvaluacionId.Should().Be(evaluacion.Id);
        evento.ProgramaId.Should().Be(evaluacion.ProgramaId);
        evento.CicloId.Should().Be(evaluacion.CicloId);
        evento.PostulacionId.Should().Be(evaluacion.PostulacionId);
        evento.EvaluadorId.Should().Be(evaluacion.EvaluadorId);
        evento.FechaLimite.Should().Be(Limite.Valor);
        evento.OcurridoEn.Should().Be(Ahora);
    }

    [Fact]
    public void DosAsignaciones_TienenIdsDistintos() =>
        Evaluacion.Asignar(CicloId.Nuevo(), ProgramaId.Nuevo(), PostulacionId.Nuevo(), PostulanteId.Nuevo(),
                UsuarioId.Nuevo(), Limite, Ahora).Id
            .Should().NotBe(Evaluacion.Asignar(CicloId.Nuevo(), ProgramaId.Nuevo(), PostulacionId.Nuevo(),
                PostulanteId.Nuevo(), UsuarioId.Nuevo(), Limite, Ahora).Id);

    [Fact]
    public void LaAsignada_PuedeAnularsePorDesactivacionDelMiembro()
    {
        var evaluacion = Evaluacion.Asignar(
            CicloId.Nuevo(), ProgramaId.Nuevo(), PostulacionId.Nuevo(), PostulanteId.Nuevo(), UsuarioId.Nuevo(),
            Limite, Ahora);

        evaluacion.AnularPorDesactivacionDelMiembro(Ahora.AddDays(1)).EsExito.Should().BeTrue();

        evaluacion.EsValida.Should().BeFalse();
    }
}

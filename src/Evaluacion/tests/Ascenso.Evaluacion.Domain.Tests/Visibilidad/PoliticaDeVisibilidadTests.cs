using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Visibilidad;
using EvaluacionDomain = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;
using static Ascenso.Evaluacion.Domain.Tests.Ciclos.CicloDePrueba;

namespace Ascenso.Evaluacion.Domain.Tests.Visibilidad;

/// <summary>
/// Política de visibilidad de puntuaciones cruzadas y del Coordinador (HU-19: CA-19.3, CA-19.4, CA-19.6, RD-75, RD-76).
/// </summary>
public class PoliticaDeVisibilidadTests
{
    private readonly PoliticaDeVisibilidad _politica = new();

    private static EvaluacionDomain EvaluacionEnEstado(EstadoEvaluacion estado) =>
        EvaluacionDomain.Restaurar(
            EvaluacionId.Nuevo(),
            CicloId.Nuevo(),
            ProgramaId.Nuevo(),
            PostulacionId.Nuevo(),
            UsuarioId.Nuevo(),
            estado);

    [Fact]
    public void PeriodoAbierto_RechazaPuntuacionesCruzadasConRevisionAbierta()
    {
        var ciclo = ConRubricaCongelada();
        var propia = EvaluacionEnEstado(EstadoEvaluacion.Enviada);

        var resultado = _politica.PuedeVerPuntuacionesCruzadas(ciclo.Periodo, propia);

        resultado.Error.Should().Be(EvaluacionErrors.RevisionAbierta);
    }

    [Fact]
    public void PeriodoCerradoYPropiaEnviada_PermiteVerPuntuacionesCruzadas()
    {
        var ciclo = ConRubricaCongelada();
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora.AddDays(5)).EsExito.Should().BeTrue();
        var propia = EvaluacionEnEstado(EstadoEvaluacion.Enviada);

        var resultado = _politica.PuedeVerPuntuacionesCruzadas(ciclo.Periodo, propia);

        resultado.EsExito.Should().BeTrue();
    }

    [Fact]
    public void PeriodoCerradoYPropiaAnulada_NiegaAccesoConPuntuacionesAccesoDenegado()
    {
        var ciclo = ConRubricaCongelada();
        ciclo.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora.AddDays(5)).EsExito.Should().BeTrue();
        var propia = EvaluacionEnEstado(EstadoEvaluacion.Anulada);

        var resultado = _politica.PuedeVerPuntuacionesCruzadas(ciclo.Periodo, propia);

        resultado.Error.Should().Be(EvaluacionErrors.PuntuacionesAccesoDenegado);
    }

    [Fact]
    public void CA_19_6_CoordinadorVePuntuacionesSoloConElPeriodoCerrado()
    {
        var noIniciado = ConRubricaVigente();
        var abierto = ConRubricaCongelada();
        var cerrado = ConRubricaCongelada();
        cerrado.CerrarPeriodoDeRevision(AvanceDeRevision.Vacio, UsuarioId.Nuevo(), Ahora.AddDays(5)).EsExito.Should().BeTrue();

        _politica.CoordinadorPuedeVerPuntuaciones(noIniciado.Periodo).Should().BeFalse();
        _politica.CoordinadorPuedeVerPuntuaciones(abierto.Periodo).Should().BeFalse();
        _politica.CoordinadorPuedeVerPuntuaciones(cerrado.Periodo).Should().BeTrue();
    }
}

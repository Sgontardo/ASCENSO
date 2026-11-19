using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;

namespace Ascenso.Evaluacion.Domain.Tests.Evaluaciones;

// Alias dentro del namespace: "Evaluacion" también es un segmento de "Ascenso.Evaluacion".
using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

public class AnularPorDesactivacionDelMiembroTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 18, 10, 0, 0, TimeSpan.Zero);

    private static Evaluacion EnEstado(EstadoEvaluacion estado) =>
        Evaluacion.Restaurar(
            EvaluacionId.Nuevo(), CicloId.Nuevo(), ProgramaId.Nuevo(), PostulacionId.Nuevo(), UsuarioId.Nuevo(),
            estado);

    [Theory]
    [InlineData(EstadoEvaluacion.Asignada)]
    [InlineData(EstadoEvaluacion.EnBorrador)]
    public void CA_14_4_EvaluacionPendiente_PasaAAnulada_ConMotivoMiembroDesactivado(EstadoEvaluacion estadoInicial)
    {
        var evaluacion = EnEstado(estadoInicial);

        var resultado = evaluacion.AnularPorDesactivacionDelMiembro(Ahora);

        resultado.EsExito.Should().BeTrue();
        evaluacion.Estado.Should().Be(EstadoEvaluacion.Anulada);
        evaluacion.MotivoDeAnulacion.Should().Be(MotivoDeAnulacion.MiembroDesactivado);
        evaluacion.AnuladaEn.Should().Be(Ahora);
        evaluacion.EsValida.Should().BeFalse();
    }

    [Fact]
    public void AlAnular_RegistraEvaluacionAnulada_ConLosDatosParaLaReasignacion()
    {
        var evaluacion = EnEstado(EstadoEvaluacion.Asignada);

        evaluacion.AnularPorDesactivacionDelMiembro(Ahora);

        var evento = evaluacion.EventosPendientes.Should().ContainSingle()
            .Which.Should().BeOfType<EvaluacionAnulada>().Subject;
        evento.EvaluacionId.Should().Be(evaluacion.Id);
        evento.ProgramaId.Should().Be(evaluacion.ProgramaId);
        evento.PostulacionId.Should().Be(evaluacion.PostulacionId);
        evento.EvaluadorId.Should().Be(evaluacion.EvaluadorId);
        evento.Motivo.Should().Be(MotivoDeAnulacion.MiembroDesactivado);
        evento.OcurridoEn.Should().Be(Ahora);
    }

    [Theory]
    [InlineData(EstadoEvaluacion.Enviada)]
    [InlineData(EstadoEvaluacion.Anulada)]
    public void CA_14_4_EvaluacionEnviadaOAnulada_NoCambia_NiRegistraEvento(EstadoEvaluacion estadoInicial)
    {
        var evaluacion = EnEstado(estadoInicial);

        var resultado = evaluacion.AnularPorDesactivacionDelMiembro(Ahora);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Should().Be(EvaluacionErrors.TransicionNoPermitida);
        evaluacion.Estado.Should().Be(estadoInicial);
        evaluacion.EventosPendientes.Should().BeEmpty();
    }

    [Theory]
    [InlineData(EstadoEvaluacion.Asignada, true)]
    [InlineData(EstadoEvaluacion.EnBorrador, true)]
    [InlineData(EstadoEvaluacion.Enviada, true)]
    [InlineData(EstadoEvaluacion.Anulada, false)]
    public void RD_07_SoloLaAnulada_NoEsValida(EstadoEvaluacion estado, bool esperada)
    {
        EnEstado(estado).EsValida.Should().Be(esperada);
    }
}

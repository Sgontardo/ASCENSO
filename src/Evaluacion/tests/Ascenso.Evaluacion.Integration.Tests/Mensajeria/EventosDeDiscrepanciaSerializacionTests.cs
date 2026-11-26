using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;

namespace Ascenso.Evaluacion.Integration.Tests.Mensajeria;

/// <summary>
/// HU-22: los tres eventos nuevos viajan al outbox y la bitácora con ids como uuid, ProgramaId para la bitácora y
/// sin notas ni comentarios por criterio (RD-91, RD-94, RD-95).
/// </summary>
public class EventosDeDiscrepanciaSerializacionTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    private readonly SerializadorDeEventos _serializador = new();

    [Fact]
    public void EvaluacionAdicionalSolicitada_SerializaIdsComoUuidYProgramaParaLaBitacora()
    {
        var evento = new EvaluacionAdicionalSolicitada(
            EvaluacionId.Nuevo(), ProgramaId.Nuevo(), CicloId.Nuevo(), PostulacionId.Nuevo(),
            UsuarioId.Nuevo(), Ahora.AddDays(7), Ahora);

        var json = _serializador.Serializar(evento);

        json.Should().Contain($"\"evaluacionId\":\"{evento.EvaluacionId.Valor}\"");
        json.Should().Contain($"\"programaId\":\"{evento.ProgramaId.Valor}\"");
        json.Should().Contain($"\"cicloId\":\"{evento.CicloId.Valor}\"");
        json.Should().Contain($"\"postulacionId\":\"{evento.PostulacionId.Valor}\"");
        json.Should().Contain($"\"evaluadorId\":\"{evento.EvaluadorId.Valor}\"");
        SerializadorDeEventos.ProgramaDe(evento).Should().Be(evento.ProgramaId.Valor);

        var vuelta = (EvaluacionAdicionalSolicitada)_serializador.Deserializar(
            nameof(EvaluacionAdicionalSolicitada), json);
        vuelta.Should().Be(evento);
    }

    [Fact]
    public void DiscrepanciaResuelta_LlevaFormaJustificacionIdAdicionalYActorsinNotasNiComentarios()
    {
        var adicional = EvaluacionId.Nuevo();
        var coordinador = UsuarioId.Nuevo();
        var evento = new DiscrepanciaResuelta(
            CicloId.Nuevo(), ProgramaId.Nuevo(), PostulacionId.Nuevo(),
            Discrepancia.FormaEvaluacionAdicional, null, adicional, coordinador, Ahora);

        var json = _serializador.Serializar(evento);

        json.Should().Contain($"\"forma\":\"{Discrepancia.FormaEvaluacionAdicional}\"");
        json.Should().Contain($"\"evaluacionAdicionalId\":\"{adicional.Valor}\"");
        json.Should().Contain($"\"actorId\":\"{coordinador.Valor}\"");
        json.Should().Contain($"\"programaId\":\"{evento.ProgramaId.Valor}\"");
        json.Should().NotContain("notas");
        json.Should().NotContain("comentario");

        var vuelta = (DiscrepanciaResuelta)_serializador.Deserializar(nameof(DiscrepanciaResuelta), json);
        vuelta.Should().Be(evento);
    }

    [Fact]
    public void DiscrepanciaResuelta_DeDecisionJustificada_ConservaElTextoYNoReferenciaUnaAdicional()
    {
        var evento = new DiscrepanciaResuelta(
            CicloId.Nuevo(), ProgramaId.Nuevo(), PostulacionId.Nuevo(),
            Discrepancia.FormaDecisionJustificada, "Los comentarios explican la diferencia", null,
            UsuarioId.Nuevo(), Ahora);

        var json = _serializador.Serializar(evento);
        var vuelta = (DiscrepanciaResuelta)_serializador.Deserializar(nameof(DiscrepanciaResuelta), json);

        vuelta.Forma.Should().Be(Discrepancia.FormaDecisionJustificada);
        vuelta.Justificacion.Should().Be("Los comentarios explican la diferencia");
        vuelta.EvaluacionAdicionalId.Should().BeNull();
    }

    [Fact]
    public void EvaluacionAdicionalVencida_SerializaIdsComoUuidYProgramaParaLaBitacora()
    {
        var evento = new EvaluacionAdicionalVencida(
            EvaluacionId.Nuevo(), ProgramaId.Nuevo(), CicloId.Nuevo(), PostulacionId.Nuevo(),
            UsuarioId.Nuevo(), Ahora.AddDays(-1), Ahora);

        var json = _serializador.Serializar(evento);

        json.Should().Contain($"\"evaluacionId\":\"{evento.EvaluacionId.Valor}\"");
        json.Should().Contain($"\"evaluadorId\":\"{evento.EvaluadorId.Valor}\"");
        SerializadorDeEventos.ProgramaDe(evento).Should().Be(evento.ProgramaId.Valor);

        var vuelta = (EvaluacionAdicionalVencida)_serializador.Deserializar(
            nameof(EvaluacionAdicionalVencida), json);
        vuelta.Should().Be(evento);
    }
}

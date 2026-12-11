using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;

namespace Ascenso.Evaluacion.Integration.Tests.Mensajeria;

/// <summary>
/// HU-16 / HU-64 (RF-07, RF-29): el identificador de lote de <c>EvaluadorAsignado</c> es aditivo y los mensajes
/// históricos sin <c>loteId</c> se deserializan con <c>LoteId == null</c>.
/// </summary>
public class LoteIdSerializacionTests
{
    private readonly SerializadorDeEventos _serializador = new();

    [Fact]
    public void EvaluadorAsignado_HistoricoSinLoteId_DeserializaConLoteNulo()
    {
        var json = $$"""
            {"evaluacionId":"{{EvaluacionId.Nuevo().Valor}}","programaId":"{{ProgramaId.Nuevo().Valor}}",
             "cicloId":"{{CicloId.Nuevo().Valor}}","postulacionId":"{{PostulacionId.Nuevo().Valor}}",
             "evaluadorId":"{{UsuarioId.Nuevo().Valor}}","fechaLimite":"2026-12-15T10:00:00+00:00",
             "ocurridoEn":"2026-11-28T10:00:00+00:00","eventoId":"{{Guid.NewGuid()}}"}
            """;

        var evento = (EvaluadorAsignado)_serializador.Deserializar(nameof(EvaluadorAsignado), json);

        evento.LoteId.Should().BeNull();
    }
}

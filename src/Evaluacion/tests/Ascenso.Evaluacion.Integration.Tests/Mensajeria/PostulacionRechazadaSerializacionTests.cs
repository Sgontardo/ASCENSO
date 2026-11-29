using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;

namespace Ascenso.Evaluacion.Integration.Tests.Mensajeria;

/// <summary>
/// RD-109: el evento <see cref="PostulacionRechazada"/> evoluciona de forma retrocompatible con HU-20; los
/// mensajes históricos sin <c>Motivo</c> se siguen deserializando con el motivo por puntaje mínimo.
/// </summary>
public class PostulacionRechazadaSerializacionTests
{
    private readonly SerializadorDeEventos _serializador = new();

    [Fact]
    public void MensajeHistoricoDeHu20_SinMotivo_SeDeserializaConElMotivoPorPuntajeMinimo()
    {
        var json = $$"""
            {
              "cicloId": "{{Guid.NewGuid()}}",
              "programaId": "{{Guid.NewGuid()}}",
              "postulacionId": "{{Guid.NewGuid()}}",
              "postulanteId": "{{Guid.NewGuid()}}",
              "puntajeConsolidado": 55.50,
              "puntajeMinimo": 60.00,
              "ocurridoEn": "2026-11-18T10:00:00+00:00"
            }
            """;

        var evento = (PostulacionRechazada)_serializador.Deserializar(
            nameof(PostulacionRechazada), json);

        evento.PuntajeMinimo.Should().Be(60.00m);
        evento.Motivo.Should().Be(PostulacionRechazada.MotivoPorPuntajeMinimo);
    }

    [Fact]
    public void MensajeDeCierre_RondaConPuntajeNuloYSuMotivo()
    {
        var original = new PostulacionRechazada(
            CicloId.Nuevo(), ProgramaId.Nuevo(), PostulacionId.Nuevo(), PostulanteId.Nuevo(),
            80.25m, null, DateTimeOffset.UtcNow)
        {
            Motivo = ListaDeEspera.MotivoDeRechazoPorCierre
        };

        var json = _serializador.Serializar(original);
        var vuelta = (PostulacionRechazada)_serializador.Deserializar(nameof(PostulacionRechazada), json);

        vuelta.PuntajeMinimo.Should().BeNull();
        vuelta.Motivo.Should().Be("No otorgada por falta de cupo o presupuesto");
        vuelta.PostulacionId.Should().Be(original.PostulacionId);
    }
}

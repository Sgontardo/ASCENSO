using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;

namespace Ascenso.Evaluacion.Integration.Tests.Mensajeria;

/// <summary>
/// HU-21 RD-88 y RD-89 con el serializador real de bitácora/outbox: el resumen de discrepancias es aditivo y los
/// mensajes publicados antes de incorporarlo se interpretan con lista vacía no nula.
/// </summary>
public class RankingConsolidadoCompatibilidadTests
{
    private readonly SerializadorDeEventos _serializador = new();

    private static string ContenidoAnterior(CicloId ciclo, ProgramaId programa, Guid eventoId, string campoExtra = "") =>
        $$"""
        {"cicloId":"{{ciclo.Valor}}","programaId":"{{programa.Valor}}","cantidadDePostulaciones":2,
        "ultimaPosicionDentro":1,"cantidadDeDiscrepancias":0,"cantidadDeCasosLimite":0,
        "ocurridoEn":"2026-11-25T10:00:00+00:00","eventoId":"{{eventoId}}"{{campoExtra}}}
        """;

    [Fact]
    public void RD_89_ContenidoAntiguoDelOutboxSinElCampo_DeserializaConListaVaciaNoNula()
    {
        var ciclo = CicloId.Nuevo();
        var programa = ProgramaId.Nuevo();
        var eventoId = Guid.NewGuid();

        var evento = (RankingConsolidado)_serializador.Deserializar(
            nameof(RankingConsolidado), ContenidoAnterior(ciclo, programa, eventoId));

        evento.CicloId.Should().Be(ciclo);
        evento.ProgramaId.Should().Be(programa);
        evento.EventoId.Should().Be(eventoId);
        evento.Discrepancias.Should().NotBeNull();
        evento.Discrepancias.Should().BeEmpty();
    }

    [Fact]
    public void RD_89_ContenidoAntiguoConDiscrepanciasNulas_DeserializaConListaVaciaNoNula()
    {
        var json = ContenidoAnterior(CicloId.Nuevo(), ProgramaId.Nuevo(), Guid.NewGuid(), ",\"discrepancias\":null");

        var evento = (RankingConsolidado)_serializador.Deserializar(nameof(RankingConsolidado), json);

        evento.Discrepancias.Should().NotBeNull();
        evento.Discrepancias.Should().BeEmpty();
    }

    [Fact]
    public void RD_88_IdaYVueltaConElSerializadorReal_ConservaLosDatosDelResumen()
    {
        var evento = new RankingConsolidado(
            CicloId.Nuevo(), ProgramaId.Nuevo(), 2, 1, 2, 0, new DateTimeOffset(2026, 11, 25, 10, 0, 0, TimeSpan.Zero))
        {
            Discrepancias =
            [
                new ResumenDeDiscrepancia(PostulacionId.Nuevo(), "Ana", 25.00m, 20.00m),
                new ResumenDeDiscrepancia(PostulacionId.Nuevo(), "Carla", 25.00m, 20.00m)
            ]
        };

        var json = _serializador.Serializar(evento);
        var vuelta = (RankingConsolidado)_serializador.Deserializar(nameof(RankingConsolidado), json);

        json.Should().Contain("\"discrepancias\"");
        vuelta.CicloId.Should().Be(evento.CicloId);
        vuelta.CantidadDeDiscrepancias.Should().Be(2);
        vuelta.Discrepancias.Should().BeEquivalentTo(evento.Discrepancias);
    }
}

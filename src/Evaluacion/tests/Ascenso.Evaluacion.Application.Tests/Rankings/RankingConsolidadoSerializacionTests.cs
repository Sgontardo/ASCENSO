using System.Text.Json;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Application.Tests.Rankings;

/// <summary>
/// HU-21 RD-88 y RD-89: el resumen de discrepancias de <see cref="RankingConsolidado"/> es aditivo y compatible
/// con los mensajes publicados antes de incorporarlo.
/// </summary>
public class RankingConsolidadoSerializacionTests
{
    private static readonly JsonSerializerOptions Opciones = new(JsonSerializerDefaults.Web);

    private static readonly DateTimeOffset OcurridoEn = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    private static string MensajeSinDiscrepancias(Guid cicloId, Guid programaId, Guid eventoId) => $$"""
        {
          "cicloId": { "valor": "{{cicloId}}" },
          "programaId": { "valor": "{{programaId}}" },
          "cantidadDePostulaciones": 2,
          "ultimaPosicionDentro": 1,
          "cantidadDeDiscrepancias": 0,
          "cantidadDeCasosLimite": 0,
          "ocurridoEn": "2026-11-25T10:00:00+00:00",
          "eventoId": "{{eventoId}}"
        }
        """;

    [Fact]
    public void RD_89_MensajeAnteriorSinElCampo_DeserializaConListaVaciaNoNula()
    {
        var json = MensajeSinDiscrepancias(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid());

        var evento = JsonSerializer.Deserialize<RankingConsolidado>(json, Opciones)!;

        evento.Discrepancias.Should().NotBeNull();
        evento.Discrepancias.Should().BeEmpty();
    }

    [Fact]
    public void RD_89_MensajeConDiscrepanciasNulas_DeserializaConListaVaciaNoNula()
    {
        var json = MensajeSinDiscrepancias(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid())
            .TrimEnd().TrimEnd('}') + """
            , "discrepancias": null
            }
            """;

        var evento = JsonSerializer.Deserialize<RankingConsolidado>(json, Opciones)!;

        evento.Discrepancias.Should().NotBeNull();
        evento.Discrepancias.Should().BeEmpty();
    }

    [Fact]
    public void RD_88_IdaYVueltaDelFormatoNuevo_ConservaLosDatosDelResumen()
    {
        var ana = PostulacionId.Nuevo();
        var luis = PostulacionId.Nuevo();
        var evento = new RankingConsolidado(
            CicloId.Nuevo(), ProgramaId.Nuevo(), 2, 1, 2, 0, OcurridoEn)
        {
            Discrepancias =
            [
                new ResumenDeDiscrepancia(ana, "Ana", 25.00m, 20.00m),
                new ResumenDeDiscrepancia(luis, "Luis", 35.50m, 20.00m)
            ]
        };

        var json = JsonSerializer.Serialize(evento, Opciones);

        json.Should().Contain("\"discrepancias\"");
        var vuelta = JsonSerializer.Deserialize<RankingConsolidado>(json, Opciones)!;
        vuelta.CicloId.Should().Be(evento.CicloId);
        vuelta.CantidadDeDiscrepancias.Should().Be(2);
        vuelta.Discrepancias.Should().BeEquivalentTo(evento.Discrepancias);
        vuelta.OcurridoEn.Should().Be(OcurridoEn);
    }
}

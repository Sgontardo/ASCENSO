using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
using Ascenso.Evaluacion.Infrastructure.Mensajeria;

namespace Ascenso.Evaluacion.Integration.Tests.Mensajeria;

/// <summary>
/// HU-20 y HU-24 (RF-09, RF-10): los metadatos de otorgamiento son aditivos y los mensajes históricos del outbox
/// sin <c>detalleSeleccionadas</c> o sin los metadatos del propuesto se deserializan con valores por defecto.
/// </summary>
public class MetadatosDeOtorgamientoSerializacionTests
{
    private readonly SerializadorDeEventos _serializador = new();

    [Fact]
    public void RankingEmitido_HistoricoSinDetalle_DeserializaConDetalleVacioYSeleccionadasComoIds()
    {
        var ciclo = CicloId.Nuevo();
        var programa = ProgramaId.Nuevo();
        var coordinador = UsuarioId.Nuevo();
        var seleccionada = PostulacionId.Nuevo();
        var json = $$"""
            {"cicloId":"{{ciclo.Valor}}","programaId":"{{programa.Valor}}","coordinadorId":"{{coordinador.Valor}}",
             "ultimaPosicionDentro":1,"cupoUsado":1,"presupuestoUsado":100.00,"seleccionadas":["{{seleccionada.Valor}}"],
             "listaDeEspera":[],"rechazadasPorMinimo":[],"vigenciaListaDeEspera":"2027-01-31",
             "ocurridoEn":"2026-11-28T10:00:00+00:00","eventoId":"{{Guid.NewGuid()}}"}
            """;

        var evento = (RankingEmitido)_serializador.Deserializar(nameof(RankingEmitido), json);

        evento.CicloId.Should().Be(ciclo);
        evento.Seleccionadas.Should().ContainSingle().Which.Should().Be(seleccionada);
        evento.DetalleSeleccionadas.Should().NotBeNull();
        evento.DetalleSeleccionadas.Should().BeEmpty();
    }

    [Fact]
    public void PostulanteDeListaDeEsperaPropuesto_HistoricoSinMetadatos_DeserializaConValoresPorDefecto()
    {
        var ciclo = CicloId.Nuevo();
        var programa = ProgramaId.Nuevo();
        var postulacion = PostulacionId.Nuevo();
        var postulante = PostulanteId.Nuevo();
        var json = $$"""
            {"cicloId":"{{ciclo.Valor}}","programaId":"{{programa.Valor}}","postulacionId":"{{postulacion.Valor}}",
             "postulanteId":"{{postulante.Valor}}","nombreDelPostulante":"Ana","posicion":1,"puntajeConsolidado":90.00,
             "montoEstimado":1000.00,"montoLiberado":1000.00,"motivo":"OfertaExpirada",
             "ocurridoEn":"2026-11-28T10:00:00+00:00","eventoId":"{{Guid.NewGuid()}}"}
            """;

        var evento = (PostulanteDeListaDeEsperaPropuesto)_serializador.Deserializar(
            nameof(PostulanteDeListaDeEsperaPropuesto), json);

        evento.PostulacionId.Should().Be(postulacion);
        evento.Identificacion.Should().BeEmpty();
        evento.UniversidadId.Should().BeNull();
        evento.CarreraId.Should().BeNull();
        evento.PeriodoAcademicoId.Should().BeNull();
    }

    [Fact]
    public void PostulanteDeListaDeEsperaPropuesto_ConMetadatos_ConservaLosDatosEnLaIdaYVuelta()
    {
        var universidad = Guid.NewGuid();
        var carrera = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        var evento = new PostulanteDeListaDeEsperaPropuesto(
            CicloId.Nuevo(), ProgramaId.Nuevo(), PostulacionId.Nuevo(), PostulanteId.Nuevo(), "Ana", 1,
            90m, 1000m, 1000m, MotivoDeLiberacionDeCupo.OfertaExpirada,
            new DateTimeOffset(2026, 11, 28, 10, 0, 0, TimeSpan.Zero))
        {
            Identificacion = "V-12345678",
            UniversidadId = universidad,
            CarreraId = carrera,
            PeriodoAcademicoId = periodo
        };

        var json = _serializador.Serializar(evento);
        var vuelta = (PostulanteDeListaDeEsperaPropuesto)_serializador.Deserializar(
            nameof(PostulanteDeListaDeEsperaPropuesto), json);

        json.Should().Contain("\"identificacion\"").And.Contain("\"universidadId\"")
            .And.Contain("\"carreraId\"").And.Contain("\"periodoAcademicoId\"");
        vuelta.Identificacion.Should().Be("V-12345678");
        vuelta.UniversidadId.Should().Be(universidad);
        vuelta.CarreraId.Should().Be(carrera);
        vuelta.PeriodoAcademicoId.Should().Be(periodo);
    }
}

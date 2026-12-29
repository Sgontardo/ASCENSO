using System.Text.Json;
using Ascenso.Programas.Application.Ofertas;
using Ascenso.Programas.Domain.Ofertas.Events;

namespace Ascenso.Programas.Application.Tests.Ofertas;

/// <summary>HU-34 tareas 3.1/3.3: textos de la carta y bitácora de los tres eventos.</summary>
public class TextosYBitacoraDeOfertasTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TextoDeCobertura_SegunModalidad_DescribeElBeneficio()
    {
        TextosDeLaCarta.TextoDeCobertura(Cobertura.Total()).Should().Be("Cobertura total");
        TextosDeLaCarta.TextoDeCobertura(Cobertura.Parcial(50).Valor).Should().Be("Cobertura parcial (50 %)");
        TextosDeLaCarta.TextoDeCobertura(Cobertura.MontoFijo(Dinero.Crear(300m).Valor).Valor).Should().Be("Monto fijo por periodo");
    }

    [Fact]
    public void TextoDeCondicion_ConSusLimites()
    {
        static CondicionDePermanencia C(decimal? min, decimal? max, bool obligatoria, TipoDeDato tipo = TipoDeDato.Numero)
            => CondicionDePermanencia.Crear("Horas de servicio", tipo, min, max, obligatoria, Consecuencia.LlamadoDeAtencion, false).Valor;

        TextosDeLaCarta.TextoDeCondicion(C(10m, 20m, true)).Should().Be("Horas de servicio: entre 10 y 20 (obligatoria)");
        TextosDeLaCarta.TextoDeCondicion(C(10m, null, false)).Should().Be("Horas de servicio: mínimo 10");
        TextosDeLaCarta.TextoDeCondicion(C(null, 20m, false)).Should().Be("Horas de servicio: máximo 20");
        TextosDeLaCarta.TextoDeCondicion(C(null, null, true, TipoDeDato.SiNo)).Should().Be("Horas de servicio (obligatoria)");
    }

    [Fact]
    public async Task Bitacora_EmitidaRechazadaYCostoFaltante_SinDatosPersonales()
    {
        var bitacora = Substitute.For<IBitacora>();
        var oferta = Guid.NewGuid();
        var postulacion = Guid.NewGuid();
        var universidad = Guid.NewGuid();

        await new OfertaEmitidaBitacoraHandler(bitacora).Handle(new DomainEventNotification<OfertaEmitida>(
            new OfertaEmitida(oferta, Guid.NewGuid(), Guid.NewGuid(), postulacion, Guid.NewGuid(), universidad, Guid.NewGuid(), Guid.NewGuid(),
                600m, 4, true, Ahora.AddDays(10), "cartas/x.pdf", "Ranking", Ahora), Guid.NewGuid(), "Coordinador", "Emisión"), CancellationToken.None);
        await new PostulacionRechazadaPorDobleBeneficioBitacoraHandler(bitacora).Handle(new DomainEventNotification<PostulacionRechazadaPorDobleBeneficio>(
            new PostulacionRechazadaPorDobleBeneficio(postulacion, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "B", Guid.NewGuid(), Ahora),
            Guid.NewGuid(), "Coordinador", "Emisión"), CancellationToken.None);
        await new CostoDeMatriculaFaltanteBitacoraHandler(bitacora).Handle(new DomainEventNotification<CostoDeMatriculaFaltante>(
            new CostoDeMatriculaFaltante(universidad, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), postulacion, "Emisión de oferta", Ahora),
            Guid.NewGuid(), "Coordinador", "Emisión"), CancellationToken.None);

        var entradas = bitacora.ReceivedCalls().Select(c => c.GetArguments()[0]).OfType<BitacoraEntry>().ToList();
        entradas.Select(e => (e.Evento, e.AgregadoId)).Should().Equal(
            (nameof(OfertaEmitida), oferta), (nameof(PostulacionRechazadaPorDobleBeneficio), postulacion), (nameof(CostoDeMatriculaFaltante), universidad));
        entradas[1].Justificacion.Should().Contain("doble beneficio");
        JsonSerializer.Serialize(entradas[0].Datos).Should().Contain("600").And.NotContain("PostulanteId");
    }
}

using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Ofertas.Events;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;

namespace Ascenso.Programas.Domain.Tests.Ofertas;

/// <summary>HU-36 tarea 2.1: expirar la oferta (CA-36.1, CA-36.3, CA-36.5; INV-OFE-04, INV-OFE-08).</summary>
public class ExpiracionDeOfertaTests
{
    // Emitida el 30-nov-2026 con 10 días: límite 10-dic-2026 23:59:59 (Caracas).
    private static readonly DateTimeOffset Emision = new(2026, 11, 30, 14, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Limite = new(2026, 12, 10, 23, 59, 59, TimeSpan.FromHours(-4));
    private static readonly DateTimeOffset Medianoche = new(2026, 12, 11, 0, 0, 0, TimeSpan.FromHours(-4));
    private static readonly Guid Postulante = Guid.NewGuid();

    private static OfertaDeBeca Oferta()
    {
        var o = OfertaDeBeca.Emitir(Guid.NewGuid(),
            new DatosDeOferta(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Postulante, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), OrigenDeOferta.Ranking),
            TipoCobertura.Parcial, 1_200m, Dinero.Crear(600m).Valor, 4, [], false, 10,
            ReferenciaDeArchivo.Crear("cartas/p/o.pdf", "application/pdf", 100).Valor, Guid.NewGuid(), Emision).Valor;
        o.LimpiarEventos();
        return o;
    }

    [Fact]
    public void CA361_CA365_VencidaSinRespuesta_QuedaExpirada()
    {
        var o = Oferta();
        var version = o.Version;

        var r = o.Expirar(Medianoche);

        r.EsExito.Should().BeTrue();
        o.Estado.Should().Be(EstadoOferta.Expirada);
        o.Estado.Should().NotBe(EstadoOferta.Rechazada);
        o.Version.Should().Be(version + 1);
        var e = o.EventosDominio.OfType<OfertaExpirada>().Single();
        (e.OfertaId, e.ProgramaId, e.CicloId, e.PostulacionId, e.PostulanteId, e.FechaLimiteDeRespuesta, e.OcurridoEn).Should()
            .Be((o.Id, o.ProgramaId, o.CicloId, o.PostulacionId, Postulante, Limite, Medianoche));
    }

    [Fact]
    public void EnPlazo_NoExpira()
    {
        var o = Oferta();

        o.Expirar(Limite).Error.Should().Be(OfertaErrors.NoVencida);
        o.EstaVencida(Limite).Should().BeFalse();
        o.EstaVencida(Medianoche).Should().BeTrue();
        o.Estado.Should().Be(EstadoOferta.Emitida);
    }

    [Fact]
    public void CA363_RespondidaATiempo_NoExpira_YNoExpiraDosVeces()
    {
        var aceptada = Oferta();
        aceptada.Aceptar(Postulante, VerificacionDeDobleBeneficio.Permitida, Guid.NewGuid(), Guid.NewGuid(), Limite.AddMinutes(-1));
        aceptada.LimpiarEventos();

        aceptada.Expirar(Medianoche).Error.Codigo.Should().Be(OfertaErrors.CodigoYaRespondida);
        aceptada.EstaVencida(Medianoche).Should().BeFalse();
        aceptada.EventosDominio.Should().BeEmpty();

        var expirada = Oferta();
        expirada.Expirar(Medianoche);
        expirada.LimpiarEventos();
        expirada.Expirar(Medianoche.AddMinutes(5)).Error.Codigo.Should().Be(OfertaErrors.CodigoYaRespondida);
        expirada.EventosDominio.Should().BeEmpty();
    }
}

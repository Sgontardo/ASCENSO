using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class AnulacionTests
{
    private static readonly DateTimeOffset Ahora = DateTimeOffset.Parse("2026-12-03T18:00:00Z");

    [Theory]
    [InlineData(DestinoDeAnulacion.Admitir, EstadoPostulacion.EnEvaluacion)]
    [InlineData(DestinoDeAnulacion.Reabrir, EstadoPostulacion.EnVerificacion)]
    public void AnulaConJustificacionYConservaDocumentos(DestinoDeAnulacion destino, EstadoPostulacion estado)
    {
        var post = Crear();
        var documentos = post.Documentos;
        var coordinador = Guid.NewGuid();
        var fecha = destino == DestinoDeAnulacion.Reabrir ? Ahora.AddDays(1) : (DateTimeOffset?)null;
        var resultado = post.AnularNoElegible(" Constancia entregada en físico ", destino, fecha, coordinador, false, Ahora);
        Assert.Equal("Constancia entregada en físico", resultado.Valor);
        Assert.Equal(estado, post.Estado);
        Assert.Null(post.MotivoNoElegible);
        Assert.Same(documentos, post.Documentos);
        Assert.Equal(new CambioDeEstado(EstadoPostulacion.NoElegible, estado, Ahora, coordinador.ToString()), post.UltimoCambio);
        if (fecha.HasValue)
        {
            var incompleta = PoliticaCompletitudDocumental.Evaluar([new("Constancia", EstadoDocumento.Rechazado)]);
            Assert.True(post.ResolverCompletitud(incompleta, fecha.Value, fecha.Value));
            Assert.True(post.AnularNoElegible("Nueva evidencia", DestinoDeAnulacion.Admitir, null, coordinador, false, fecha.Value).EsExitoso);
        }
    }

    [Fact]
    public void RechazaJustificacionVaciaFechaVencidaRankingEmitidoYEstadoDistinto()
    {
        var post = Crear();
        var coordinador = Guid.NewGuid();
        Assert.Equal("Anulacion.JustificacionInvalida", post.AnularNoElegible(" ", DestinoDeAnulacion.Admitir, null, coordinador, false, Ahora).Error.Codigo);
        Assert.Equal("Anulacion.FechaInvalida", post.AnularNoElegible("Motivo", DestinoDeAnulacion.Reabrir, Ahora, coordinador, false, Ahora).Error.Codigo);
        Assert.Equal("Anulacion.RankingEmitido", post.AnularNoElegible("Motivo", DestinoDeAnulacion.Admitir, null, coordinador, true, Ahora).Error.Codigo);
        Assert.Equal(EstadoPostulacion.NoElegible, post.Estado);
        Assert.Equal("Anulacion.NoEsNoElegible", Crear(EstadoPostulacion.EnEvaluacion)
            .AnularNoElegible("Motivo", DestinoDeAnulacion.Admitir, null, coordinador, false, Ahora).Error.Codigo);
    }

    private static Postulacion Crear(EstadoPostulacion estado = EstadoPostulacion.NoElegible) => Postulacion.Restaurar(
        Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, estado, "POS-1", Ahora.AddDays(-3),
        [new(Guid.NewGuid(), "Constancia", true, true)], new("Documentación incompleta", ["Constancia"]));
}

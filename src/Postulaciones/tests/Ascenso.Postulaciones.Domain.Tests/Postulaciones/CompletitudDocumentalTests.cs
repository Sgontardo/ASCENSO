using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class CompletitudDocumentalTests
{
    private static readonly DateTimeOffset Limite = new(2037, 6, 10, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void EvaluarCompletitud_AprobadosYCargados_ReportaSinRevisar()
    {
        Assert.Empty(PoliticaCompletitudDocumental.Evaluar([
            new("A", EstadoDocumento.Aprobado), new("B", EstadoDocumento.Aprobado), new("C", EstadoDocumento.Aprobado)
        ]).DocumentosSinRevisar);
        var resultado = PoliticaCompletitudDocumental.Evaluar([
            new("A", EstadoDocumento.Aprobado), new("B", EstadoDocumento.Cargado)
        ]);
        Assert.Null(resultado.Motivo);
        Assert.Equal("B", Assert.Single(resultado.DocumentosSinRevisar));
    }

    [Fact]
    public void EvaluarCompletitud_RechazadosYSinVersion_ReportaFaltantes()
    {
        var resultado = PoliticaCompletitudDocumental.Evaluar([
            new("Ausente", null), new("Rechazado", EstadoDocumento.Rechazado), new("Presente", EstadoDocumento.Cargado)
        ]);
        Assert.Equal("Documentación incompleta", resultado.Motivo!.Motivo);
        Assert.Equal(new[] { "Ausente", "Rechazado" }, resultado.Motivo.Documentos);
    }

    [Theory]
    [InlineData(EstadoPostulacion.Recibida, EstadoPostulacion.Recibida)]
    [InlineData(EstadoPostulacion.Retirada, EstadoPostulacion.Retirada)]
    [InlineData(EstadoPostulacion.EnVerificacion, EstadoPostulacion.EnEvaluacion)]
    public void ResolverCompletitud_EnVerificacion_ResuelveDesdeVencimiento(EstadoPostulacion origen, EstadoPostulacion destino)
    {
        var post = Postulacion.Restaurar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            null, origen, null, null, []);
        var resultado = PoliticaCompletitudDocumental.Evaluar([new("A", EstadoDocumento.Aprobado)]);
        Assert.False(post.ResolverCompletitud(resultado, Limite, Limite.AddTicks(-1)));
        Assert.Equal(destino != origen, post.ResolverCompletitud(resultado, Limite, Limite));
        Assert.Equal(destino, post.Estado);
        if (destino != origen)
            Assert.Equal(new CambioDeEstado(origen, destino, Limite, "Sistema"), post.UltimoCambio);
        Assert.False(post.ResolverCompletitud(resultado, Limite, Limite.AddMinutes(1)));
    }
}

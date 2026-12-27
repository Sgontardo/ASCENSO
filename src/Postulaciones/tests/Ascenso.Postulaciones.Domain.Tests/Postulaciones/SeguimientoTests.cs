using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class SeguimientoTests
{
    private static readonly DateTimeOffset Ahora = DateTimeOffset.Parse("2026-12-02T15:00:00Z");

    [Theory]
    [InlineData(EstadoPostulacion.EnPreparacion, "No enviada")]
    [InlineData(EstadoPostulacion.SinEfecto, "No enviada")]
    [InlineData(EstadoPostulacion.Recibida, "Recibida")]
    [InlineData(EstadoPostulacion.EnVerificacion, "En verificación")]
    [InlineData(EstadoPostulacion.EnEvaluacion, "En evaluación")]
    [InlineData(EstadoPostulacion.NoElegible, "No elegible")]
    [InlineData(EstadoPostulacion.Otorgada, "Otorgada")]
    [InlineData(EstadoPostulacion.Rechazada, "Rechazada")]
    [InlineData(EstadoPostulacion.Retirada, "Retirada")]
    public void NombreVisible_EstadosDePostulacion_UsaNombresDelPrd(EstadoPostulacion estado, string nombre) => Assert.Equal(nombre, EstadoVisibleDePostulacion.Nombre(estado));

    [Fact]
    public void EvaluarAcciones_PlazoVigente_IndicaCorreccionesPermitidas()
    {
        var fecha = Ahora.AddDays(1);
        DocumentoParaSeguimiento[] documentos = [new("Ingresos", true, EstadoDocumento.Rechazado), new("Identificación", true, null)];
        var acciones = PoliticaDeProximaAccion.Evaluar(EstadoPostulacion.EnVerificacion, false, false, fecha, fecha, Ahora, documentos);
        Assert.Equal("Reemplazar", Assert.Single(acciones).Tipo);
        Assert.Equal("Ingresos", acciones[0].Documento);
        Assert.Equal(fecha, acciones[0].FechaLimite);
        Assert.Equal(2, PoliticaDeProximaAccion.Evaluar(EstadoPostulacion.EnVerificacion, false, true, fecha, fecha, Ahora, documentos).Count);
        Assert.Empty(PoliticaDeProximaAccion.Evaluar(EstadoPostulacion.EnVerificacion, false, true, fecha, fecha, fecha, documentos));
        Assert.Empty(PoliticaDeProximaAccion.Evaluar(EstadoPostulacion.EnEvaluacion, false, true, fecha, fecha, Ahora, documentos));
        Assert.Empty(PoliticaDeProximaAccion.Evaluar(EstadoPostulacion.SinEfecto, true, false, fecha, fecha, Ahora, documentos));
    }

    [Theory]
    [InlineData(EstadoPostulacion.EnEvaluacion, true)]
    [InlineData(EstadoPostulacion.Recibida, false)]
    [InlineData(EstadoPostulacion.Retirada, false)]
    public void AplicarResultado_EstadoEnEvaluacion_PermiteResultado(EstadoPostulacion estado, bool permitido)
    {
        Postulacion Crear() => Postulacion.Restaurar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null,
            estado, null, Ahora.AddDays(-3), []);
        var rechazada = Crear();
        var otorgada = Crear();
        var oferta = Guid.NewGuid();
        Assert.Equal(permitido, rechazada.Rechazar(Ahora));
        Assert.Equal(permitido, otorgada.Otorgar(oferta, Ahora));
        Assert.Equal(permitido ? EstadoPostulacion.Rechazada : estado, rechazada.Estado);
        Assert.Equal(permitido ? EstadoPostulacion.Otorgada : estado, otorgada.Estado);
        Assert.Equal(permitido ? oferta : (Guid?)null, otorgada.OfertaId);
        Assert.False(otorgada.Rechazar(Ahora));
    }
}

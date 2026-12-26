using Ascenso.Postulaciones.Domain.Ciclos;
using Ascenso.Postulaciones.Domain.Postulaciones;

namespace Ascenso.Postulaciones.Domain.Tests.Postulaciones;

public sealed class CierreDePostulacionTests
{
    private static readonly DateTimeOffset Ahora = new(2037, 6, 10, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(EstadoPostulacion.Recibida, EstadoCiclo.Cerrado, EstadoPostulacion.EnVerificacion)]
    [InlineData(EstadoPostulacion.EnPreparacion, EstadoCiclo.Cerrado, EstadoPostulacion.SinEfecto)]
    [InlineData(EstadoPostulacion.Retirada, EstadoCiclo.Cerrado, EstadoPostulacion.Retirada)]
    [InlineData(EstadoPostulacion.EnEvaluacion, EstadoCiclo.Cerrado, EstadoPostulacion.EnEvaluacion)]
    [InlineData(EstadoPostulacion.Recibida, EstadoCiclo.Abierto, EstadoPostulacion.Recibida)]
    public void Cerrar_SegunEstado_AplicaTransicionesPermitidas(EstadoPostulacion origen, EstadoCiclo ciclo, EstadoPostulacion esperado)
    {
        var postulacion = Postulacion.Restaurar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
            null, origen, null, null, []);
        var cambio = postulacion.PasarAVerificacion(ciclo, Ahora) || postulacion.DejarSinEfecto(ciclo, Ahora);
        Assert.Equal(esperado != origen, cambio);
        Assert.Equal(esperado, postulacion.Estado);
        if (cambio)
            Assert.Equal(new CambioDeEstado(origen, esperado, Ahora, "Sistema"), postulacion.UltimoCambio);
        else
            Assert.Null(postulacion.UltimoCambio);
        Assert.False(postulacion.PasarAVerificacion(ciclo, Ahora));
        Assert.False(postulacion.DejarSinEfecto(ciclo, Ahora));
    }

    [Fact]
    public void RegistrarResumen_CicloCerrado_AceptaSoloUno()
    {
        var ciclo = CicloPostulacion.Restaurar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "2037-1",
            Ahora.AddDays(-1), Ahora, Ahora.AddDays(5), 20, null, null, [], new([], [], "Total", "4"), EstadoCiclo.Abierto);
        var coordinador = Guid.NewGuid();
        var totales = new TotalesDeCierre(0, 3, 1, 1);
        Assert.False(ciclo.MarcarCierreProcesado(coordinador, totales, Ahora));
        ciclo.Cerrar(Ahora);
        ciclo.ExtraerEventos();
        Assert.True(ciclo.MarcarCierreProcesado(coordinador, totales, Ahora));
        Assert.False(ciclo.MarcarCierreProcesado(coordinador, totales with { TotalEnVerificacion = 2 }, Ahora));
        Assert.True(ciclo.CierreProcesado);
        Assert.Equal(totales, ciclo.TotalesCierre);
        Assert.False(totales.SinEnvios);
        Assert.Equal(coordinador, Assert.Single(ciclo.Eventos.OfType<ResumenDeCicloProcesado>()).CoordinadorId);
    }
}

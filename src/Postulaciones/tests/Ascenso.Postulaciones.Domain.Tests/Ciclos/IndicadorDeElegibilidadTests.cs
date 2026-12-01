using Ascenso.Postulaciones.Domain.Ciclos;

namespace Ascenso.Postulaciones.Domain.Tests.Ciclos;

public sealed class IndicadorDeElegibilidadTests
{
    [Fact]
    public void ComparaLaCarreraDentroDeLaUniversidadDelPerfil()
    {
        var primera = Guid.NewGuid();
        var segunda = Guid.NewGuid();
        var medicina = Guid.NewGuid();
        var informatica = Guid.NewGuid();
        var copia = new ElegibilidadHeredada([primera, segunda], [medicina, informatica], "Total", "4 periodos",
            [new(primera, [medicina]), new(segunda, [informatica])]);

        Assert.Equal(ResultadoDeElegibilidad.Elegible, IndicadorDeElegibilidad.Calcular(copia, primera, medicina));
        Assert.Equal(ResultadoDeElegibilidad.CarreraNoElegible, IndicadorDeElegibilidad.Calcular(copia, segunda, medicina));
        Assert.Equal(ResultadoDeElegibilidad.UniversidadNoElegible,
            IndicadorDeElegibilidad.Calcular(copia, Guid.NewGuid(), medicina));
    }
}

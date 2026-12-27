using Ascenso.GestionDeBecas.Application.Pausas;
namespace Ascenso.GestionDeBecas.Application.Tests;

public class UrgenciaDePausaTests
{
    [Theory]
    [InlineData(0, 0, false)]
    [InlineData(0, 1, false)]
    [InlineData(1, 0, true)]
    [InlineData(1, 1, false)]
    [InlineData(3, 2, true)]
    [InlineData(3, 3, false)]
    [InlineData(3, 4, false)]
    [InlineData(7, 6, true)]
    [InlineData(7, 7, false)]
    public void UrgenciaDePausa_EnElLimite_AplicaLimiteExclusivo(int umbral, int dias, bool urgente)
    {
        var hoy = new DateOnly(2027,12,31);
        Assert.Equal(urgente, new PoliticaDeUrgenciaDePausa(umbral).EsUrgente(hoy, hoy.AddDays(dias)));
    }

    [Fact]
    public void UrgenciaDePausa_ConValoresNegativos_RechazaOperacion() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new PoliticaDeUrgenciaDePausa(-1));
}

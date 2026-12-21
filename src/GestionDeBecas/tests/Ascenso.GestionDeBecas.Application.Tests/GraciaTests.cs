using Ascenso.GestionDeBecas.Application.Conclusion;
namespace Ascenso.GestionDeBecas.Application.Tests;
public class GraciaTests
{
    [Theory]
    [InlineData(null, 6, false)]
    [InlineData(false, 1, true)]
    [InlineData(true, 4, false)]
    [InlineData(true, 5, true)]
    public void Respeta_gracia_y_consulta(bool? pagos, int dias, bool esperado)
    {
        var hoy = new DateOnly(2027,1,1);
        Assert.Equal(esperado, new PoliticaDeGracia(5).Permite(pagos, hoy.AddDays(-dias), hoy));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public void Sin_dias_de_gracia_concluye_sin_espera_pero_mantiene_fail_closed(bool? pagos, bool esperado)
    {
        var hoy = new DateOnly(2027, 1, 1);
        Assert.Equal(esperado, new PoliticaDeGracia(0).Permite(pagos, null, hoy));
    }
}

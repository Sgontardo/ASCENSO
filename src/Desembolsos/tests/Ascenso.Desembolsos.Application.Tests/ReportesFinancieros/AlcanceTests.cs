using Xunit;
using Ascenso.Desembolsos.Application.ReportesFinancieros;
using NSubstitute;

public class AlcanceTests
{
    [Fact]
    public void Coordinador()
    {
        var propio = Guid.NewGuid();
        Assert.Null(AlcanceDelProgramaBehavior.Filtrar([Guid.NewGuid()], [propio]));
        Assert.Equal(new[] { propio }, AlcanceDelProgramaBehavior.Filtrar(null, [propio]));
        Assert.Null(AlcanceDelProgramaBehavior.Filtrar(null, []));
    }
}

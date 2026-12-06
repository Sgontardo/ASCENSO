using Ascenso.Administracion.Domain.Calendario;
using static Ascenso.Administracion.Domain.Tests.Calendario.CalendarioDePrueba;

namespace Ascenso.Administracion.Domain.Tests.Calendario;

public class ValueObjectsDelCalendarioTests
{
    [Theory]
    [InlineData("2026-1")]
    [InlineData("2026-2")]
    [InlineData("2027-3")]
    [InlineData(" 2026-2 ")]
    public void CodigoDePeriodo_ConFormatoAAAAN_EsValido(string valor)
    {
        var codigo = CodigoDePeriodo.Crear(valor);

        codigo.EsExito.Should().BeTrue();
        codigo.Valor.Valor.Should().Be(valor.Trim());
    }

    [Theory]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("2026")]
    [InlineData("2026-I")]
    [InlineData("2026-4")]
    [InlineData("26-1")]
    public void CodigoDePeriodo_SinFormatoAAAAN_EsInvalido(string? valor)
    {
        CodigoDePeriodo.Crear(valor).Error.Codigo.Should().Be("Validacion.CodigoDePeriodo");
    }

    [Fact]
    public void CodigoDePeriodo_ExponeAnioYNumero()
    {
        var codigo = Codigo("2026-2");

        codigo.Anio.Should().Be(2026);
        codigo.Numero.Should().Be(2);
    }

    [Fact]
    public void RangoDeFechas_ConFinAnteriorAlInicio_SeRechaza()
    {
        RangoDeFechas.Crear(new DateOnly(2027, 3, 1), new DateOnly(2027, 2, 1)).Error
            .Should().Be(CalendarioErrors.FechasInvertidas);
    }

    [Fact]
    public void RangoDeFechas_ConInicioIgualAlFin_SeRechaza()
    {
        RangoDeFechas.Crear(new DateOnly(2027, 3, 1), new DateOnly(2027, 3, 1)).EsFallo.Should().BeTrue();
    }

    [Theory]
    [InlineData("2026-07-15", "2026-12-15", true)]  // CA-78.2
    [InlineData("2026-07-31", "2026-12-15", true)]  // comparten el último día
    [InlineData("2026-08-01", "2026-12-15", false)]
    [InlineData("2025-09-01", "2026-01-31", false)]
    public void RangoDeFechas_DetectaSolapamiento(string inicio, string fin, bool seSolapa)
    {
        Rango("2026-02-01", "2026-07-31").SeSolapaCon(Rango(inicio, fin)).Should().Be(seSolapa);
    }
}

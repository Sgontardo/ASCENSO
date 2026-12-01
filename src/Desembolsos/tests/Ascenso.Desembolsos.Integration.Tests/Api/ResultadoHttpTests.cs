using Ascenso.Desembolsos.Api.Http;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Integration.Tests.Api;

public class ResultadoHttpTests
{
    [Theory]
    [InlineData("General.AccesoDenegado", 403)]
    [InlineData("General.NoEncontrado", 404)]
    [InlineData("Concurrencia.Conflicto", 409)]
    [InlineData("DatosDePago.YaRegistrados", 409)]
    [InlineData("Validacion.Datos", 400)]
    [InlineData("DatosDePago.FormatoDeCuentaInvalido", 422)]
    [InlineData("DatosDePago.BecaNoPermiteRegistro", 422)]
    public void Traduce_el_codigo_del_error_al_estado_http(string codigo, int esperado) =>
        ResultadoHttp.EstadoPara(new Error(codigo, "m")).Should().Be(esperado);
}

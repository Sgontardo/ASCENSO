using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Comun;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Ascenso.Desembolsos.Application.Tests.Desembolsos;

public sealed class HardeningDeDesembolsosHandlerTests
{
    [Fact]
    public async Task ObtenerDesembolsosProgramados_permite_rol_Integracion_sin_2FA_para_Area5()
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.TieneRol("Integracion").Returns(true);
        usuario.Tiene2FA.Returns(false);

        var queries = Substitute.For<IDesembolsosProgramadosQueries>();
        queries.ObtenerProgramadosAsync(null, null, Arg.Any<CancellationToken>())
            .Returns(Array.Empty<DesembolsoProgramadoDto>());

        var handler = new ObtenerDesembolsosProgramadosHandler(usuario, queries);
        var resultado = await handler.Handle(new ObtenerDesembolsosProgramados(), CancellationToken.None);

        resultado.EsExito.Should().BeTrue();
        await queries.Received(1).ObtenerProgramadosAsync(null, null, Arg.Any<CancellationToken>());
    }
}

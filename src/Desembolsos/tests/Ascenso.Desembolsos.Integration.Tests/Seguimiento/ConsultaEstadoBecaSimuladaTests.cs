using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Seguimiento;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Seguimiento;

public class ConsultaEstadoBecaSimuladaTests
{
    [Fact]
    public async Task Devuelve_una_beca_Activa_del_becario_del_token()
    {
        var becarioId = BecarioId.Nuevo();
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.BecarioId.Returns((BecarioId?)becarioId);

        var r = await new ConsultaEstadoBecaSimulada(usuario).ObtenerAsync(BecaId.Nuevo(), CancellationToken.None);

        r.Should().Be(new InformacionDeBeca(becarioId, EstadoDeLaBeca.Activa));
    }

    [Fact]
    public async Task Sin_becario_en_el_token_devuelve_null()
    {
        var usuario = Substitute.For<IUsuarioActual>();
        usuario.BecarioId.Returns((BecarioId?)null);

        (await new ConsultaEstadoBecaSimulada(usuario).ObtenerAsync(BecaId.Nuevo(), CancellationToken.None))
            .Should().BeNull();
    }
}

using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Revisiones;
using Ascenso.Desembolsos.Domain.Comun;
using NSubstitute;

namespace Ascenso.Desembolsos.Application.Tests.Revisiones;

public sealed class ObtenerAlertasDeRevisionTests
{
    [Fact]
    public async Task ObtenerAlertasDeRevision_ConCoordinadorAutorizado_UsaProgramasVigentes()
    {
        var actual = Substitute.For<IUsuarioActual>();
        actual.UsuarioId.Returns(new UsuarioId(Guid.NewGuid()));
        actual.TieneRol("Coordinador").Returns(true);
        actual.Tiene2FA.Returns(true);
        var alcance = Substitute.For<IAlcanceDeAlertasDeRevision>();
        IReadOnlyCollection<Guid> programas = new[] { Guid.NewGuid(), Guid.NewGuid() };
        alcance.Obtener(actual.UsuarioId, default).Returns(Result.Exito(programas));
        var consultas = Substitute.For<IRevisionesDeSuspensionQueries>();
        var handler = new ObtenerAlertasDeRevisionDeSuspensionHandler(actual, alcance, consultas);

        Assert.True((await handler.Handle(new(), default)).EsExito);
        await consultas.Received(1).AlertasVigentes(programas, default);
    }

    [Fact]
    public async Task ObtenerAlertasDeRevision_SinSegundoFactor_DeniegaConsulta()
    {
        var actual = Substitute.For<IUsuarioActual>();
        actual.TieneRol("Coordinador").Returns(true);
        var alcance = Substitute.For<IAlcanceDeAlertasDeRevision>();
        var consultas = Substitute.For<IRevisionesDeSuspensionQueries>();
        var handler = new ObtenerAlertasDeRevisionDeSuspensionHandler(actual, alcance, consultas);

        Assert.Equal(Error.AccesoDenegado, (await handler.Handle(new(), default)).Error);
        await consultas.DidNotReceive().AlertasVigentes(Arg.Any<IReadOnlyCollection<Guid>>(), default);
    }
}

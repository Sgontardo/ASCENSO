using Ascenso.GestionDeBecas.Application.Periodos;
using Ascenso.GestionDeBecas.Domain.Comun;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Application.Tests;

public class ConsultarUsoDePeriodoQueryHandlerTests
{
    [Theory]
    [InlineData("abc")]
    [InlineData("2026-0")]
    [InlineData("2026")]
    [InlineData("")]
    [InlineData(null)]
    public async Task Handle_CodigoInvalido_DevuelveErrorDeValidacion(string? codigo)
    {
        var consulta = Substitute.For<IConsultaUsoDePeriodo>();
        var handler = new ConsultarUsoDePeriodoQueryHandler(consulta);

        var resultado = await handler.Handle(new ConsultarUsoDePeriodoQuery(codigo!), default);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be(PeriodoErrors.CodigoInvalido.Codigo);
        await consulta.DidNotReceiveWithAnyArgs().MotivoDeUsoAsync(default!, default);
    }

    [Fact]
    public async Task Handle_PeriodoLigado_DevuelveEnUsoYPrimerMotivo()
    {
        var consulta = Substitute.For<IConsultaUsoDePeriodo>();
        consulta.MotivoDeUsoAsync("2026-2", Arg.Any<CancellationToken>())
            .Returns("El periodo tiene becas ligadas");
        var handler = new ConsultarUsoDePeriodoQueryHandler(consulta);

        var resultado = await handler.Handle(new ConsultarUsoDePeriodoQuery("2026-2"), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Codigo.Should().Be("2026-2");
        resultado.Valor.EnUso.Should().BeTrue();
        resultado.Valor.Motivo.Should().Be("El periodo tiene becas ligadas");
        await consulta.Received(1).MotivoDeUsoAsync("2026-2", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_CodigoRomano_LoNormalizaANumerico()
    {
        var consulta = Substitute.For<IConsultaUsoDePeriodo>();
        consulta.MotivoDeUsoAsync("2026-1", Arg.Any<CancellationToken>())
            .Returns("El periodo tiene renovaciones ligadas");
        var handler = new ConsultarUsoDePeriodoQueryHandler(consulta);

        var resultado = await handler.Handle(new ConsultarUsoDePeriodoQuery("2026-I"), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Codigo.Should().Be("2026-1");
        resultado.Valor.EnUso.Should().BeTrue();
        await consulta.Received(1).MotivoDeUsoAsync("2026-1", Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task Handle_PeriodoSinUso_DevuelveEnUsoFalso()
    {
        var consulta = Substitute.For<IConsultaUsoDePeriodo>();
        consulta.MotivoDeUsoAsync("2026-3", Arg.Any<CancellationToken>()).Returns((string?)null);
        var handler = new ConsultarUsoDePeriodoQueryHandler(consulta);

        var resultado = await handler.Handle(new ConsultarUsoDePeriodoQuery("2026-3"), default);

        resultado.EsExito.Should().BeTrue();
        resultado.Valor.Codigo.Should().Be("2026-3");
        resultado.Valor.EnUso.Should().BeFalse();
        resultado.Valor.Motivo.Should().BeNull();
    }

    [Fact]
    public async Task Handle_FalloDeLectura_DevuelvePeriodoNoDisponible()
    {
        var consulta = Substitute.For<IConsultaUsoDePeriodo>();
        consulta.MotivoDeUsoAsync("2026-2", Arg.Any<CancellationToken>())
            .Returns<string?>(_ => throw new InvalidOperationException("lectura falló"));
        var handler = new ConsultarUsoDePeriodoQueryHandler(consulta);

        var resultado = await handler.Handle(new ConsultarUsoDePeriodoQuery("2026-2"), default);

        resultado.EsFallo.Should().BeTrue();
        resultado.Error.Codigo.Should().Be("Periodo.NoDisponible");
    }
}

using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Infrastructure.Seguimiento;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Seguimiento;

public class ConsultaEstadoBecaRegistroTests
{
    private static IConfiguration Config(params (string Clave, string? Valor)[] valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores.Select(v => new KeyValuePair<string, string?>(v.Clave, v.Valor)))
            .Build();

    private static IServiceProvider Construir(IConfiguration config, bool esDesarrollo)
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton(Substitute.For<IUsuarioActual>());
        servicios.AgregarConsultaEstadoBeca(config, esDesarrollo);
        return servicios.BuildServiceProvider();
    }

    private static IConsultaEstadoBeca Resolver(IServiceProvider sp) =>
        sp.CreateScope().ServiceProvider.GetRequiredService<IConsultaEstadoBeca>();

    [Fact]
    public void Fuera_de_Development_sin_URL_no_arranca()
    {
        var accion = () => Construir(Config(), esDesarrollo: false);

        accion.Should().Throw<InvalidOperationException>().WithMessage("*SEGUIMIENTO_URL*");
    }

    [Fact]
    public void Fuera_de_Development_el_adaptador_simulado_no_arranca()
    {
        var accion = () => Construir(
            Config(("SEGUIMIENTO_URL", "http://seguimiento.test"), ("SEGUIMIENTO_SIMULADO", "true")),
            esDesarrollo: false);

        accion.Should().Throw<InvalidOperationException>().WithMessage("*SEGUIMIENTO_SIMULADO*");
    }

    [Fact]
    public void En_Development_sin_URL_usa_el_simulado()
    {
        Resolver(Construir(Config(), esDesarrollo: true)).Should().BeOfType<ConsultaEstadoBecaSimulada>();
    }

    [Fact]
    public void En_Development_con_simulado_explicito_usa_el_simulado_aunque_haya_URL()
    {
        var sp = Construir(
            Config(("SEGUIMIENTO_URL", "http://seguimiento.test"), ("SEGUIMIENTO_SIMULADO", "true")),
            esDesarrollo: true);

        Resolver(sp).Should().BeOfType<ConsultaEstadoBecaSimulada>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Con_URL_valida_usa_el_adaptador_http(bool esDesarrollo)
    {
        var sp = Construir(Config(("SEGUIMIENTO_URL", "http://seguimiento.test/gw")), esDesarrollo);

        Resolver(sp).Should().BeOfType<ConsultaEstadoBecaSeguimiento>();
    }

    [Fact]
    public void URL_invalida_no_arranca()
    {
        var accion = () => Construir(Config(("SEGUIMIENTO_URL", "esto no es una url")), esDesarrollo: true);

        accion.Should().Throw<InvalidOperationException>().WithMessage("*SEGUIMIENTO_URL*");
    }
}

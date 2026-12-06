using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Infrastructure.Calendario;
using Ascenso.Desembolsos.Infrastructure.Programas;
using Ascenso.Desembolsos.Infrastructure.Seguimiento;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

public class RegistroDeAdaptadoresTests
{
    private static IConfiguration Config(params (string Clave, string? Valor)[] valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores.ToDictionary(v => v.Clave, v => v.Valor))
            .Build();

    // ── IBecaOtorgadaPort ────────────────────────────────────────────────────

    [Fact]
    public void Beca_otorgada_simulada_fuera_de_Development_impide_arrancar()
    {
        var accion = () => new ServiceCollection()
            .AgregarBecaOtorgadaPort(Config(("SEGUIMIENTO_SIMULADO", "true")), esDesarrollo: false);

        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Beca_otorgada_sin_url_fuera_de_Development_impide_arrancar()
    {
        var accion = () => new ServiceCollection().AgregarBecaOtorgadaPort(Config(), esDesarrollo: false);

        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Beca_otorgada_con_url_invalida_impide_arrancar()
    {
        var accion = () => new ServiceCollection()
            .AgregarBecaOtorgadaPort(Config(("SEGUIMIENTO_URL", "ftp://x")), esDesarrollo: true);

        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Beca_otorgada_sin_url_en_Development_usa_el_simulado()
    {
        var servicios = new ServiceCollection().AgregarBecaOtorgadaPort(Config(), esDesarrollo: true);
        using var proveedor = servicios.BuildServiceProvider();

        proveedor.GetRequiredService<IBecaOtorgadaPort>().Should().BeOfType<BecaOtorgadaPortSimulado>();
    }

    // ── IConsultaDePeriodo ───────────────────────────────────────────────────

    [Fact]
    public void Periodo_simulado_fuera_de_Development_impide_arrancar()
    {
        var accion = () => new ServiceCollection()
            .AgregarConsultaDePeriodo(Config(("AREA7_CALENDARIO_SIMULADO", "true")), esDesarrollo: false);

        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Periodo_sin_url_fuera_de_Development_impide_arrancar()
    {
        var accion = () => new ServiceCollection().AgregarConsultaDePeriodo(Config(), esDesarrollo: false);

        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Periodo_sin_url_en_Development_usa_el_simulado()
    {
        var servicios = new ServiceCollection().AgregarConsultaDePeriodo(Config(), esDesarrollo: true);
        using var proveedor = servicios.BuildServiceProvider();

        proveedor.GetRequiredService<IConsultaDePeriodo>().Should().BeOfType<ConsultaDePeriodoSimulada>();
    }

    // ── IDatosDePagoDelConvenioPort ──────────────────────────────────────────

    [Fact]
    public void Convenio_simulado_fuera_de_Development_impide_arrancar()
    {
        var accion = () => new ServiceCollection()
            .AgregarDatosDePagoDelConvenio(Config(("AREA3_PROGRAMAS_SIMULADO", "true")), esDesarrollo: false);

        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Convenio_sin_url_fuera_de_Development_impide_arrancar()
    {
        var accion = () => new ServiceCollection().AgregarDatosDePagoDelConvenio(Config(), esDesarrollo: false);

        accion.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Convenio_sin_url_en_Development_usa_el_simulado()
    {
        var servicios = new ServiceCollection().AgregarDatosDePagoDelConvenio(Config(), esDesarrollo: true);
        using var proveedor = servicios.BuildServiceProvider();

        proveedor.GetRequiredService<IDatosDePagoDelConvenioPort>().Should().BeOfType<DatosDePagoDelConvenioSimulado>();
    }
}

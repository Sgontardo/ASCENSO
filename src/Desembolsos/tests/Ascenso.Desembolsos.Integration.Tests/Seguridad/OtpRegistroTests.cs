using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Infrastructure.Seguridad;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Seguridad;

public class OtpRegistroTests
{
    private static IConfiguration Config(params (string Clave, string? Valor)[] valores) =>
        new ConfigurationBuilder()
            .AddInMemoryCollection(valores.Select(v => new KeyValuePair<string, string?>(v.Clave, v.Valor)))
            .Build();

    private static IServiceProvider Construir(IConfiguration config, bool esDesarrollo)
    {
        var servicios = new ServiceCollection();
        servicios.AddSingleton(Substitute.For<IReloj>());
        servicios.AddSingleton(typeof(ILogger<>), typeof(LoggerFactoryWrapper<>));
        servicios.AgregarServicioOtp(config, esDesarrollo);
        return servicios.BuildServiceProvider();
    }

    private sealed class LoggerFactoryWrapper<T> : ILogger<T>
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => false;
        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) { }
    }

    private static IServicioOtp Resolver(IServiceProvider sp) =>
        sp.CreateScope().ServiceProvider.GetRequiredService<IServicioOtp>();

    [Fact]
    public void Fuera_de_Development_sin_URL_no_arranca()
    {
        var accion = () => Construir(Config(), esDesarrollo: false);

        accion.Should().Throw<InvalidOperationException>().WithMessage("*IDENTIDAD_URL*");
    }

    [Fact]
    public void Fuera_de_Development_el_adaptador_simulado_no_arranca()
    {
        var accion = () => Construir(
            Config(("IDENTIDAD_URL", "http://identidad.test"), ("IDENTIDAD_SIMULADO", "true")),
            esDesarrollo: false);

        accion.Should().Throw<InvalidOperationException>().WithMessage("*IDENTIDAD_SIMULADO*");
    }

    [Fact]
    public void En_Development_sin_URL_usa_el_simulado() =>
        Resolver(Construir(Config(), esDesarrollo: true)).Should().BeOfType<ServicioOtpSimulado>();

    [Fact]
    public void En_Development_con_simulado_explicito_usa_el_simulado_aunque_haya_URL()
    {
        var sp = Construir(
            Config(("IDENTIDAD_URL", "http://identidad.test"), ("IDENTIDAD_SIMULADO", "true")),
            esDesarrollo: true);

        Resolver(sp).Should().BeOfType<ServicioOtpSimulado>();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Con_URL_valida_usa_el_adaptador_http(bool esDesarrollo)
    {
        var sp = Construir(Config(("IDENTIDAD_URL", "http://identidad.test/gw")), esDesarrollo);

        Resolver(sp).Should().BeOfType<ServicioOtpIdentidad>();
    }

    [Fact]
    public void URL_invalida_no_arranca()
    {
        var accion = () => Construir(Config(("IDENTIDAD_URL", "esto no es una url")), esDesarrollo: true);

        accion.Should().Throw<InvalidOperationException>().WithMessage("*IDENTIDAD_URL*");
    }

    [Fact]
    public void Resolver_ConCredencialesM2M_ResuelveProveedorDeTokenDeServicio()
    {
        var sp = Construir(Config(
            ("IDENTIDAD_URL", "http://identidad.test"),
            ("KEYCLOAK_URL", "http://keycloak.test"),
            ("KEYCLOAK_REALM", "ascenso"),
            ("DESEMBOLSOS_IDENTIDAD_CLIENT_ID", "desembolsos-identidad"),
            ("DESEMBOLSOS_IDENTIDAD_CLIENT_SECRET", "secreto-de-prueba")), esDesarrollo: true);

        sp.GetRequiredService<ProveedorDeTokenDeServicio>().Should().NotBeNull();
        Resolver(sp).Should().BeOfType<ServicioOtpIdentidad>();
    }
}

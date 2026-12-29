using Ascenso.Programas.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Ascenso.Programas.Integration.Tests.Apoyo;

public class ConfiguracionDelOutboxTests
{
    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("   ", true)]
    [InlineData("true", true)]
    [InlineData("false", false)]
    public void RegistrarDespacho_SegunConfiguracion_RespetaHabilitacion(string? valor, bool habilitado)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Programas"] = "Host=127.0.0.1;Database=ascenso_programas",
            ["PROGRAMAS_CLAVE_CIFRADO"] = BaseDeDatosFixture.ClaveDeCifrado,
            [DependencyInjection.ClaveHangfireHabilitado] = valor,
        }).Build();
        var servicios = new ServiceCollection();

        servicios.AddInfrastructure(config);

        servicios.Any(s => s.ServiceType == typeof(IHostedService)
            && s.ImplementationType?.Name == "RegistroDeTrabajosRecurrentes").Should().Be(habilitado);
    }
}

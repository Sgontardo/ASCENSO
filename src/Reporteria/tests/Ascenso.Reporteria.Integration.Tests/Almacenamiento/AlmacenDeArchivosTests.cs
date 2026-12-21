using Ascenso.Reporteria.Application.Abstracciones;
using Ascenso.Reporteria.Infrastructure;
using Ascenso.Reporteria.Infrastructure.Almacenamiento;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.Reporteria.Integration.Tests.Almacenamiento;

/// <summary>Tarea 1.4 · RD-01 / RN-13: IAlmacenDeArchivos, fail-closed y selección por configuración.</summary>
public sealed class AlmacenDeArchivosTests
{
    [Fact]
    public async Task AlmacenDeArchivosEnMemoria_GuardaLeeYEliminaCopias()
    {
        var almacen = new AlmacenDeArchivosEnMemoria();
        var ruta = "reporteria/impacto/11111111-1111-1111-1111-111111111111.pdf";
        var contenido = new byte[] { 1, 2, 3 };

        (await almacen.GuardarAsync(ruta, contenido, "application/pdf")).EsExito.Should().BeTrue();
        contenido[0] = 99;
        var leido = await almacen.LeerAsync(ruta);
        leido.EsExito.Should().BeTrue();
        leido.Valor.Should().Equal(1, 2, 3);
        leido.Valor![0] = 77;
        (await almacen.LeerAsync(ruta)).Valor.Should().Equal(1, 2, 3);

        (await almacen.EliminarAsync(ruta)).EsExito.Should().BeTrue();
        (await almacen.LeerAsync(ruta)).Valor.Should().BeNull();
        (await almacen.EliminarAsync(ruta)).EsExito.Should().BeTrue();
    }

    [Fact]
    public async Task AlmacenDeArchivosNoDisponible_DevuelveErrorEstandarEnTodasLasOperaciones()
    {
        var almacen = new AlmacenDeArchivosNoDisponible();

        (await almacen.GuardarAsync("ruta", new byte[] { 1 }, "application/pdf")).Error
            .Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        (await almacen.LeerAsync("ruta")).Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        (await almacen.EliminarAsync("ruta")).Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        AlmacenDeArchivosErrors.NoDisponible.Codigo.Should().Be("Integracion.AlmacenDeArchivosNoDisponible");
    }

    [Fact]
    public async Task AlmacenDeArchivosFirebase_SinConfiguracionFallaCerrado()
    {
        using var sinConfiguracion = new AlmacenDeArchivosFirebase(Configuracion(new Dictionary<string, string?>()));
        (await sinConfiguracion.GuardarAsync("ruta", new byte[] { 1 }, "application/pdf")).Error
            .Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        (await sinConfiguracion.LeerAsync("ruta")).Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        (await sinConfiguracion.EliminarAsync("ruta")).Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);

        using var credencialInexistente = new AlmacenDeArchivosFirebase(Configuracion(new Dictionary<string, string?>
        {
            ["FIREBASE_STORAGE_BUCKET"] = "bucket-de-prueba",
            ["FIREBASE_CREDENTIALS_PATH"] = Path.Combine(Path.GetTempPath(), $"no-existe-{Guid.NewGuid():N}.json")
        }));
        (await credencialInexistente.GuardarAsync("ruta", new byte[] { 1 }, "application/pdf")).Error
            .Should().Be(AlmacenDeArchivosErrors.NoDisponible);
    }

    [Theory]
    [InlineData("true", null, null, typeof(AlmacenDeArchivosEnMemoria))]
    [InlineData("false", null, null, typeof(AlmacenDeArchivosNoDisponible))]
    [InlineData("false", "bucket-prueba", null, typeof(AlmacenDeArchivosNoDisponible))]
    [InlineData("false", "bucket-prueba", "C:\\credenciales\\firebase.json", typeof(AlmacenDeArchivosFirebase))]
    public void DependencyInjection_EligeElAlmacenSegunLaConfiguracion(string simulado, string? bucket, string? credenciales,
        Type esperado)
    {
        var configuracion = Configuracion(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Reporteria"] = "Host=localhost;Port=5432;Database=reporteria;Username=prueba;Password=prueba",
            ["Hangfire:Habilitado"] = "false",
            ["AlmacenDeArchivos:UsarSimulado"] = simulado,
            ["FIREBASE_STORAGE_BUCKET"] = bucket,
            ["FIREBASE_CREDENTIALS_PATH"] = credenciales
        });
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AgregarInfraestructura(configuracion);
        using var proveedor = servicios.BuildServiceProvider();

        proveedor.GetRequiredService<IAlmacenDeArchivos>().Should().BeOfType(esperado);
    }

    [Fact]
    public void Simulado_fuera_de_development_rechaza_el_arranque()
    {
        using var fabrica = new FabricaConSimuladoEnProduccion();
        Action crear = () => fabrica.CreateClient();

        crear.Should().Throw<InvalidOperationException>().WithMessage("*AlmacenDeArchivos:UsarSimulado*");
    }

    private static IConfiguration Configuracion(Dictionary<string, string?> valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

    private sealed class FabricaConSimuladoEnProduccion : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("ConnectionStrings:Reporteria",
                "Host=localhost;Port=5432;Database=reporteria;Username=prueba;Password=prueba");
            builder.UseSetting("Hangfire:Habilitado", "false");
            builder.UseSetting("KEYCLOAK_URL", "http://keycloak.prueba");
            builder.UseSetting("KEYCLOAK_REALM", "ascenso");
            builder.UseSetting("KEYCLOAK_AUDIENCIA", "reporteria-api");
            builder.UseSetting("AlmacenDeArchivos:UsarSimulado", "true");
        }
    }
}

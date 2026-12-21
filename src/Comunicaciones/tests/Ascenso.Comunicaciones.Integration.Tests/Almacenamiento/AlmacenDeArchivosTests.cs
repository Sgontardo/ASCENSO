using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Consultas;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Infrastructure;
using Ascenso.Comunicaciones.Infrastructure.Almacenamiento;
using Ascenso.Comunicaciones.Infrastructure.Consultas;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using NSubstitute;

namespace Ascenso.Comunicaciones.Integration.Tests.Almacenamiento;

/// <summary>Tarea 1.4 · RD-01 / RN-13: almacén de archivos Firebase/memoria y adjuntos de consultas sanitizados.</summary>
public sealed class AlmacenDeArchivosTests
{
    [Fact]
    public async Task AlmacenDeArchivosEnMemoria_GuardaLeeYEliminaCopias()
    {
        var almacen = new AlmacenDeArchivosEnMemoria();
        var ruta = "comunicaciones/consultas/una/ruta";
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
        using var sinConfiguracion = new AlmacenDeArchivosFirebase(Configuracion(new()));
        (await sinConfiguracion.GuardarAsync("ruta", new byte[] { 1 }, "application/pdf")).Error
            .Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        (await sinConfiguracion.LeerAsync("ruta")).Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        (await sinConfiguracion.EliminarAsync("ruta")).Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);

        using var credencialInexistente = new AlmacenDeArchivosFirebase(Configuracion(new()
        {
            ["FIREBASE_STORAGE_BUCKET"] = "bucket-de-prueba",
            ["FIREBASE_CREDENTIALS_PATH"] = Path.Combine(Path.GetTempPath(), $"no-existe-{Guid.NewGuid():N}.json")
        }));
        (await credencialInexistente.GuardarAsync("ruta", new byte[] { 1 }, "application/pdf")).Error
            .Should().Be(AlmacenDeArchivosErrors.NoDisponible);
    }

    [Fact]
    public async Task AdjuntosDeConsultasEnAlmacen_UsaClaveSanitizadaYDelegaEnElAlmacen()
    {
        var almacen = Substitute.For<IAlmacenDeArchivos>();
        var consultaId = Guid.NewGuid();
        var adjuntoId = Guid.NewGuid();
        var contenido = "%PDF-1.7"u8.ToArray();
        var rutaEsperada = $"comunicaciones/consultas/{consultaId:D}/{adjuntoId:D}";
        almacen.GuardarAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito()));
        almacen.LeerAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito<byte[]?>(contenido)));
        var adjuntos = new AdjuntosDeConsultasEnAlmacen(almacen);

        var guardado = await adjuntos.GuardarAsync(consultaId, adjuntoId, "application/pdf", contenido);
        var leido = await adjuntos.LeerAsync(consultaId, adjuntoId);

        guardado.EsExito.Should().BeTrue();
        leido.EsExito.Should().BeTrue();
        leido.Valor.Should().Equal(contenido);
        rutaEsperada.Should().NotContain("constancia").And.NotContain(".pdf");
        await almacen.Received(1).GuardarAsync(rutaEsperada, contenido, "application/pdf", Arg.Any<CancellationToken>());
        await almacen.Received(1).LeerAsync(rutaEsperada, Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task AdjuntosDeConsultasEnAlmacen_PropagaElErrorYRespetandoNulo()
    {
        var almacen = Substitute.For<IAlmacenDeArchivos>();
        var consultaId = Guid.NewGuid();
        var adjuntoId = Guid.NewGuid();
        almacen.GuardarAsync(Arg.Any<string>(), Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo(AlmacenDeArchivosErrors.NoDisponible)));
        almacen.LeerAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Fallo<byte[]?>(AlmacenDeArchivosErrors.NoDisponible)));
        var adjuntos = new AdjuntosDeConsultasEnAlmacen(almacen);

        (await adjuntos.GuardarAsync(consultaId, adjuntoId, "application/pdf", new byte[] { 1 })).Error
            .Should().Be(AlmacenDeArchivosErrors.NoDisponible);
        (await adjuntos.LeerAsync(consultaId, adjuntoId)).Error.Should().Be(AlmacenDeArchivosErrors.NoDisponible);

        almacen.LeerAsync(Arg.Any<string>(), Arg.Any<CancellationToken>())
            .Returns(Task.FromResult(Result.Exito<byte[]?>(null)));
        (await adjuntos.LeerAsync(consultaId, adjuntoId)).Valor.Should().BeNull();
    }

    [Theory]
    [InlineData("true", null, null, typeof(AlmacenDeArchivosEnMemoria))]
    [InlineData("false", null, null, typeof(AlmacenDeArchivosNoDisponible))]
    [InlineData("false", "bucket-prueba", null, typeof(AlmacenDeArchivosNoDisponible))]
    [InlineData("false", "bucket-prueba", "C:\\credenciales\\firebase.json", typeof(AlmacenDeArchivosFirebase))]
    public void DependencyInjection_EligeElAlmacenSegunLaConfiguracion(string simulado, string? bucket, string? credenciales,
        Type esperado)
    {
        var valores = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Comunicaciones"] = "Host=localhost;Port=5432;Database=comunicaciones;Username=prueba;Password=prueba",
            ["Hangfire:Habilitado"] = "false",
            ["AlmacenDeArchivos:UsarSimulado"] = simulado,
            ["FIREBASE_STORAGE_BUCKET"] = bucket,
            ["FIREBASE_CREDENTIALS_PATH"] = credenciales
        };
        var configuracion = Configuracion(valores);
        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AddSingleton<IConfiguration>(configuracion);
        servicios.AddSingleton<IHostEnvironment>(new EntornoDePrueba());
        servicios.AgregarInfraestructura(configuracion);
        using var proveedor = servicios.BuildServiceProvider();

        proveedor.GetRequiredService<IAlmacenDeArchivos>().Should().BeOfType(esperado);
    }

    private static IConfiguration Configuracion(Dictionary<string, string?> valores) =>
        new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

    private sealed class EntornoDePrueba : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Development";
        public string ApplicationName { get; set; } = "Ascenso.Comunicaciones.Integration.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}

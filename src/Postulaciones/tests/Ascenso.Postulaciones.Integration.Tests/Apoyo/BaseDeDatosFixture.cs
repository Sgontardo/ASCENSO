using Ascenso.Postulaciones.Application;
using Ascenso.Postulaciones.Infrastructure;
using Ascenso.Postulaciones.Infrastructure.Contexto;
using Ascenso.Postulaciones.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Testcontainers.PostgreSql;

namespace Ascenso.Postulaciones.Integration.Tests.Apoyo;

/// <summary>
/// PostgreSQL real en un contenedor (Testcontainers), con la migración aplicada. Se comparte entre
/// las pruebas de la colección; cada prueba usa sus propias cuentas e identificaciones.
/// </summary>
public sealed class BaseDeDatosFixture : IAsyncLifetime
{
    /// <summary>Clave AES-256 (32 bytes en Base64) usada por el cifrado en reposo en las pruebas.</summary>
    public const string ClaveDeCifradoDePrueba = "3fW9uZKx2Vn7pQ4sR8tY1cB6dF0gH5jK+lM2oP7rS9w=";

    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("postulaciones")
        .Build();

    public string CadenaDeConexion => _contenedor.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();
        await using var servicios = CrearServicios();
        await using var alcance = servicios.CreateAsyncScope();
        await alcance.ServiceProvider.GetRequiredService<PostulacionesDbContext>().Database.MigrateAsync();
    }

    public Task DisposeAsync() => _contenedor.DisposeAsync().AsTask();

    public IConfiguration Configuracion() => new ConfigurationBuilder()
        .AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["ConnectionStrings:Postulaciones"] = CadenaDeConexion,
            ["POSTULACIONES_CLAVE_CIFRADO"] = ClaveDeCifradoDePrueba,
            ["Hangfire:Habilitado"] = "false"
        })
        .Build();

    /// <summary>Aplicación + infraestructura reales, con los adaptadores externos simulados.</summary>
    public ServiceProvider CrearServicios(Action<IServiceCollection>? ajustes = null)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddApplication();
        services.AddInfrastructure(Configuracion(), usarAdaptadoresSimulados: true);
        ajustes?.Invoke(services);
        return services.BuildServiceProvider();
    }
}

[CollectionDefinition(Nombre)]
public sealed class ColeccionBaseDeDatos : ICollectionFixture<BaseDeDatosFixture>
{
    public const string Nombre = "BaseDeDatos";
}

internal static class ExtensionesDePrueba
{
    /// <summary>Crea un alcance (como una solicitud HTTP) actuando como el postulante de la cuenta dada.</summary>
    public static AsyncServiceScope ComoPostulante(this ServiceProvider servicios, string cuentaId, bool correoVerificado = true)
    {
        var alcance = servicios.CreateAsyncScope();
        var usuario = alcance.ServiceProvider.GetRequiredService<ContextoDeUsuario>();
        usuario.CuentaId = cuentaId;
        usuario.CorreoVerificado = correoVerificado;
        usuario.EsPostulante = true;
        return alcance;
    }
}

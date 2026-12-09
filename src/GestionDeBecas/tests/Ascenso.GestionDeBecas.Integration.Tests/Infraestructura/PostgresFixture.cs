using Ascenso.GestionDeBecas.Application;
using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Infrastructure;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[CollectionDefinition(Nombre)]
public sealed class ColeccionPostgres : ICollectionFixture<PostgresFixture>
{
    public const string Nombre = "PostgresIntegracion";
}

/// <summary>
/// Levanta un contenedor PostgreSQL 16 con Testcontainers y permite crear bases aisladas
/// migradas exclusivamente con <c>Database.MigrateAsync()</c> (nunca <c>EnsureCreated</c>).
/// </summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .Build();

    public string CadenaBase => _contenedor.GetConnectionString();

    public async Task InitializeAsync() => await _contenedor.StartAsync();

    public async Task DisposeAsync() => await _contenedor.DisposeAsync();

    public async Task<BaseAislada> CrearBaseMigradaAsync(
        Action<IServiceCollection>? sobrescribirServicios = null,
        IDictionary<string, string?>? configuracionExtra = null)
    {
        var nombreDb = $"gestion_becas_{Guid.NewGuid():N}";

        await using (var adminConn = new NpgsqlConnection(CadenaBase))
        {
            await adminConn.OpenAsync();
            await using var cmd = adminConn.CreateCommand();
            cmd.CommandText = $"CREATE DATABASE \"{nombreDb}\";";
            await cmd.ExecuteNonQueryAsync();
        }

        var builder = new NpgsqlConnectionStringBuilder(CadenaBase) { Database = nombreDb };
        var connectionString = builder.ConnectionString;

        var valoresConfig = new Dictionary<string, string?>
        {
            ["ConnectionStrings:GestionDeBecas"] = connectionString,
            ["Hangfire:Habilitado"] = "false",
        };
        if (configuracionExtra is not null)
        {
            foreach (var par in configuracionExtra)
                valoresConfig[par.Key] = par.Value;
        }

        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(valoresConfig)
            .Build();

        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<IConfiguration>(config);
        services.AddGestionDeBecasApplication();
        services.AddGestionDeBecasInfrastructure(config);
        sobrescribirServicios?.Invoke(services);

        var provider = services.BuildServiceProvider();

        await using (var scope = provider.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            await db.Database.MigrateAsync();
        }

        return new BaseAislada(connectionString, provider);
    }
}

public sealed class BaseAislada(string cadenaDeConexion, ServiceProvider provider) : IAsyncDisposable
{
    public string CadenaDeConexion { get; } = cadenaDeConexion;
    public ServiceProvider Provider { get; } = provider;

    public AsyncServiceScope CrearScope() => Provider.CreateAsyncScope();

    public async ValueTask DisposeAsync()
    {
        await Provider.DisposeAsync();
        NpgsqlConnection.ClearPool(new NpgsqlConnection(CadenaDeConexion));
    }
}

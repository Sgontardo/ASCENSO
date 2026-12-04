using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Testcontainers.PostgreSql;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

/// <summary>Un PostgreSQL real por ejecución, con las migraciones aplicadas.</summary>
public sealed class PostgresFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder().WithImage("postgres:16").Build();

    public string CadenaDeConexion => _contenedor.GetConnectionString();

    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();
        await using var db = CrearContexto();
        await db.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _contenedor.DisposeAsync().AsTask();

    public DbContextOptions<DesembolsosDbContext> Opciones()
    {
        var opciones = new DbContextOptionsBuilder<DesembolsosDbContext>();
        opciones.ConfigurarDesembolsos(CadenaDeConexion);
        return opciones.Options;
    }

    public DesembolsosDbContext CrearContexto() => new(Opciones());
}

[CollectionDefinition(Nombre)]
public sealed class PostgresCollection : ICollectionFixture<PostgresFixture>
{
    public const string Nombre = "postgres";
}

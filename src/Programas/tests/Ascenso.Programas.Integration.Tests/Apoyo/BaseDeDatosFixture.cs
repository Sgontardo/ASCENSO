using Ascenso.Programas.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Ascenso.Programas.Integration.Tests.Apoyo;

/// <summary>
/// PostgreSQL real en un contenedor (Testcontainers), con la migración aplicada (design decisión 3).
/// Se comparte entre todas las pruebas de la colección <see cref="ColeccionPostgreSql"/>, que corren una a la vez.
/// Requiere Docker en marcha.
/// </summary>
public sealed class BaseDeDatosFixture : IAsyncLifetime
{
    private readonly PostgreSqlContainer _contenedor = new PostgreSqlBuilder()
        .WithImage("postgres:16-alpine")
        .WithDatabase("ascenso_programas")
        .Build();

    public string CadenaDeConexion => _contenedor.GetConnectionString();

    /// <summary>Clave AES-256 de prueba para los datos bancarios (HU-30); la misma para el fixture y la API.</summary>
    public static readonly string ClaveDeCifrado = Convert.ToBase64String(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));

    /// <summary>Opciones del contexto con la misma configuración que la aplicación (Npgsql, snake_case, esquema).</summary>
    public DbContextOptions<BecasDbContext> Opciones { get; private set; } = null!;

    public async Task InitializeAsync()
    {
        await _contenedor.StartAsync();
        Ascenso.Programas.Infrastructure.Persistence.Conversiones.CifradoDeDatosSensibles.ConfigurarDesde(ClaveDeCifrado);
        Opciones = BecasDbContext.Opciones(new DbContextOptionsBuilder<BecasDbContext>(), CadenaDeConexion).Options;
        await using var contexto = new BecasDbContext(Opciones);
        await contexto.Database.MigrateAsync();
    }

    public Task DisposeAsync() => _contenedor.DisposeAsync().AsTask();

    /// <summary>
    /// Vacía todas las tablas del esquema del servicio (salvo el historial de migraciones) para que cada prueba de
    /// persistencia empiece con la base limpia, como cuando usaba SQLite en memoria.
    /// </summary>
    public async Task LimpiarAsync()
    {
        await using var conexion = new NpgsqlConnection(CadenaDeConexion);
        await conexion.OpenAsync();

        var tablas = new List<string>();
        await using (var consulta = new NpgsqlCommand(
            "select table_name from information_schema.tables " +
            "where table_schema = @esquema and table_type = 'BASE TABLE' and table_name <> '__ef_migrations_history'",
            conexion))
        {
            consulta.Parameters.AddWithValue("esquema", BecasDbContext.Esquema);
            await using var lector = await consulta.ExecuteReaderAsync();
            while (await lector.ReadAsync())
                tablas.Add(lector.GetString(0));
        }

        if (tablas.Count == 0) return;
        var lista = string.Join(", ", tablas.Select(t => $"\"{BecasDbContext.Esquema}\".\"{t}\""));
        await using var truncar = new NpgsqlCommand($"truncate table {lista} restart identity cascade", conexion);
        await truncar.ExecuteNonQueryAsync();
    }
}

/// <summary>Todas las pruebas que usan PostgreSQL comparten el contenedor y corren de a una.</summary>
[CollectionDefinition(Nombre)]
public sealed class ColeccionPostgreSql : ICollectionFixture<BaseDeDatosFixture>
{
    public const string Nombre = "PostgreSQL";
}

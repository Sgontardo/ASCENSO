using Ascenso.Demo.Areas67;
using Npgsql;
using Testcontainers.PostgreSql;

namespace Ascenso.Demo.Areas67.Tests.Apoyo;

public sealed class EntornoDePrueba : IAsyncDisposable
{
    private readonly PostgreSqlContainer _contenedor;

    private EntornoDePrueba(PostgreSqlContainer contenedor, CadenasDeConexion cadenas)
    {
        _contenedor = contenedor;
        Cadenas = cadenas;
    }

    public CadenasDeConexion Cadenas { get; }

    public static async Task<EntornoDePrueba> CrearAsync()
    {
        var contenedor = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .Build();
        await contenedor.StartAsync();

        var admin = new NpgsqlConnectionStringBuilder(contenedor.GetConnectionString());
        await using (var conexion = new NpgsqlConnection(admin.ConnectionString))
        {
            await conexion.OpenAsync();
            foreach (var baseDatos in new[] { "ascenso_identidad", "ascenso_comunicaciones", "ascenso_reporteria" })
                await new NpgsqlCommand($"CREATE DATABASE {baseDatos}", conexion).ExecuteNonQueryAsync();
        }

        string CadenaPara(string baseDatos) =>
            new NpgsqlConnectionStringBuilder(admin.ConnectionString) { Database = baseDatos }.ConnectionString;

        return new EntornoDePrueba(contenedor, new CadenasDeConexion(
            CadenaPara("ascenso_identidad"),
            CadenaPara("ascenso_comunicaciones"),
            CadenaPara("ascenso_reporteria")));
    }

    public async ValueTask DisposeAsync() => await _contenedor.DisposeAsync();
}

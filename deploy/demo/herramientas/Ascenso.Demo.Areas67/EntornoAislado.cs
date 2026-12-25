using Npgsql;
using Testcontainers.PostgreSql;

namespace Ascenso.Demo.Areas67;

public static class EntornoAislado
{
    public static async Task<ResumenVerificacionAreas67> EjecutarAsync(CancellationToken ct = default)
    {
        await using var contenedor = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .Build();
        await contenedor.StartAsync(ct);

        var admin = new NpgsqlConnectionStringBuilder(contenedor.GetConnectionString());
        await using (var conexion = new NpgsqlConnection(admin.ConnectionString))
        {
            await conexion.OpenAsync(ct);
            foreach (var baseDatos in new[] { "ascenso_identidad", "ascenso_comunicaciones", "ascenso_reporteria" })
                await new NpgsqlCommand($"CREATE DATABASE {baseDatos}", conexion).ExecuteNonQueryAsync(ct);
        }

        string CadenaPara(string baseDatos) =>
            new NpgsqlConnectionStringBuilder(admin.ConnectionString) { Database = baseDatos }.ConnectionString;

        var cadenas = new CadenasDeConexion(
            CadenaPara("ascenso_identidad"),
            CadenaPara("ascenso_comunicaciones"),
            CadenaPara("ascenso_reporteria"));
        var contexto = ContextoAreas67.CrearAislado();

        await HerramientaAreas67.MigrarAsync(cadenas, ct);
        await HerramientaAreas67.SembrarAsync(cadenas, contexto, ct);
        await HerramientaAreas67.SembrarAsync(cadenas, contexto, ct);
        var resumen = await HerramientaAreas67.VerificarAsync(cadenas, contexto, ct);
        if (!resumen.EsValida)
            throw new InvalidOperationException(
                "La verificación aislada de Áreas 6 y 7 falló: " + string.Join(" | ", resumen.Errores));
        return resumen;
    }
}

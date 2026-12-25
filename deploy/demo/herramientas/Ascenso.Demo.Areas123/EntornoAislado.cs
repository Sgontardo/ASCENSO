using Npgsql;
using Testcontainers.PostgreSql;

namespace Ascenso.Demo.Areas123;

public static class EntornoAislado
{
    public static async Task<ResumenVerificacion> EjecutarAsync()
    {
        await using var contenedor = new PostgreSqlBuilder()
            .WithImage("postgres:16")
            .Build();
        await contenedor.StartAsync();

        var admin = new NpgsqlConnectionStringBuilder(contenedor.GetConnectionString());
        await using (var conexion = new NpgsqlConnection(admin.ConnectionString))
        {
            await conexion.OpenAsync();
            foreach (var baseDatos in new[] { "ascenso_programas", "ascenso_postulacion", "ascenso_evaluacion" })
                await new NpgsqlCommand($"CREATE DATABASE {baseDatos}", conexion).ExecuteNonQueryAsync();
        }

        string CadenaPara(string baseDatos) =>
            new NpgsqlConnectionStringBuilder(admin.ConnectionString) { Database = baseDatos }.ConnectionString;

        var cadenas = new CadenasDeConexion(
            CadenaPara("ascenso_programas"),
            CadenaPara("ascenso_postulacion"),
            CadenaPara("ascenso_evaluacion"));
        var contexto = ContextoAreas123.CrearAislado();

        await HerramientaAreas123.MigrarAsync(cadenas, contexto);
        await HerramientaAreas123.SembrarAsync(cadenas, contexto);
        await HerramientaAreas123.SembrarAsync(cadenas, contexto);
        var resumen = await HerramientaAreas123.VerificarAsync(cadenas, contexto);
        if (!resumen.EsValida)
            throw new InvalidOperationException(
                "La verificación aislada de Áreas 1, 2 y 3 falló: " + string.Join(" | ", resumen.Errores));
        return resumen;
    }
}

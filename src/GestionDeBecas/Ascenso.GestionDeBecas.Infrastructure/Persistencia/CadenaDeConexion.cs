using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Ascenso.GestionDeBecas.Infrastructure.Persistencia;

/// <summary>
/// Construye la cadena de conexión a PostgreSQL a partir de las variables acordadas (<c>POSTGRES_*</c>)
/// o de <c>ConnectionStrings:GestionDeBecas</c> en pruebas de integración (base-comun-docker-compose.md).
/// </summary>
public static class CadenaDeConexion
{
    public static string Resolver(IConfiguration configuracion)
    {
        var explicita = configuracion.GetConnectionString("GestionDeBecas")
            ?? configuracion.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(explicita))
            return explicita;

        var host = Valor(configuracion["POSTGRES_HOST"], "localhost");
        var portTexto = Valor(configuracion["POSTGRES_PORT"], "5432");
        var db = Valor(configuracion["POSTGRES_DB"], "ascenso_seguimiento");
        var user = Valor(configuracion["POSTGRES_USER"], "postgres");
        var pass = configuracion["POSTGRES_PASSWORD"] ?? "postgres";

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = int.TryParse(portTexto, out var puerto) ? puerto : 5432,
            Database = db,
            Username = user,
            Password = pass,
        };

        return builder.ConnectionString;
    }

    private static string Valor(string? candidato, string respaldo) =>
        string.IsNullOrWhiteSpace(candidato) ? respaldo : candidato.Trim();
}

using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Ascenso.Programas.Infrastructure.Persistence;

/// <summary>
/// Arma la cadena de conexión desde las variables POSTGRES_* de la base común (.env.example), o desde
/// ConnectionStrings:Programas si está definida (p. ej. en pruebas). Nunca se escribe en el código (design decisión 2).
/// </summary>
public static class CadenaDeConexion
{
    public const string Nombre = "Programas";

    public static string Desde(IConfiguration configuracion)
    {
        var explicita = configuracion.GetConnectionString(Nombre);
        if (!string.IsNullOrWhiteSpace(explicita))
            return explicita;

        var host = configuracion["POSTGRES_HOST"];
        if (string.IsNullOrWhiteSpace(host))
            throw new InvalidOperationException(
                "Falta la configuración de PostgreSQL: defina POSTGRES_HOST, POSTGRES_PORT, POSTGRES_DB, " +
                "POSTGRES_USER y POSTGRES_PASSWORD (ver .env.example) o ConnectionStrings:Programas.");

        return new NpgsqlConnectionStringBuilder
        {
            Host = host,
            Port = int.TryParse(configuracion["POSTGRES_PORT"], out var puerto) ? puerto : 5432,
            Database = configuracion["POSTGRES_DB"],
            Username = configuracion["POSTGRES_USER"],
            Password = configuracion["POSTGRES_PASSWORD"]
        }.ConnectionString;
    }
}

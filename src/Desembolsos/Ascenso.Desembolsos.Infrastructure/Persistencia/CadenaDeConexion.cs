using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>
/// Arma la cadena de conexión desde las variables de entorno POSTGRES_* (.env.example), o desde
/// ConnectionStrings:Desembolsos si está definida (p. ej. en pruebas). Nunca se escribe en el código.
/// </summary>
public static class CadenaDeConexion
{
    public static string Desde(IConfiguration configuracion)
    {
        var explicita = configuracion.GetConnectionString("Desembolsos");
        if (!string.IsNullOrWhiteSpace(explicita))
            return explicita;

        var host = configuracion["POSTGRES_HOST"];
        if (string.IsNullOrWhiteSpace(host))
            throw new InvalidOperationException(
                "Falta la configuración de PostgreSQL: defina POSTGRES_HOST, POSTGRES_PORT, POSTGRES_DB, " +
                "POSTGRES_USER y POSTGRES_PASSWORD (ver .env.example) o ConnectionStrings:Desembolsos.");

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

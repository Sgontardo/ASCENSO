using Microsoft.Extensions.Configuration;
using Npgsql;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

/// <summary>
/// Arma la cadena de conexión desde las variables de entorno POSTGRES_* (.env.example), o desde
/// ConnectionStrings:Postulaciones si está definida (p. ej. en pruebas). Nunca se escribe en el código.
/// </summary>
public static class CadenaDeConexion
{
    public static string Desde(IConfiguration configuracion)
    {
        var explicita = configuracion.GetConnectionString("Postulaciones");
        if (!string.IsNullOrWhiteSpace(explicita))
            return explicita;

        var host = configuracion["POSTGRES_HOST"];
        if (string.IsNullOrWhiteSpace(host))
            throw new InvalidOperationException(
                "Falta la configuración de PostgreSQL: defina POSTGRES_HOST, POSTGRES_PORT, POSTGRES_DB, " +
                "POSTGRES_USER y POSTGRES_PASSWORD (ver .env.example) o ConnectionStrings:Postulaciones.");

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

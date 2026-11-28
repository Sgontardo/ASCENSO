using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Postulaciones.Infrastructure.Persistencia;

/// <summary>
/// Fábrica usada por las herramientas de EF Core (dotnet ef migrations / database update).
/// Lee la conexión de las variables de entorno POSTGRES_* o de ConnectionStrings__Postulaciones.
/// </summary>
internal sealed class FabricaDeDiseno : IDesignTimeDbContextFactory<PostulacionesDbContext>
{
    public PostulacionesDbContext CreateDbContext(string[] args)
    {
        var configuracion = new ConfigurationBuilder().AddEnvironmentVariables().Build();

        // Para generar migraciones no hace falta una base real; para aplicarlas sí.
        var cadena = configuracion["POSTGRES_HOST"] is null && configuracion.GetConnectionString("Postulaciones") is null
            ? "Host=localhost;Database=postulaciones_diseno"
            : CadenaDeConexion.Desde(configuracion);

        var opciones = new DbContextOptionsBuilder<PostulacionesDbContext>()
            .UseNpgsql(cadena, npgsql =>
                npgsql.MigrationsHistoryTable("__ef_migrations_history", PostulacionesDbContext.Esquema))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new PostulacionesDbContext(opciones);
    }
}

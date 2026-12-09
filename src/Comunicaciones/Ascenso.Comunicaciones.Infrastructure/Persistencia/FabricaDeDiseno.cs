using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Comunicaciones.Infrastructure.Persistencia;

/// <summary>
/// Fábrica usada por las herramientas de EF Core (dotnet ef migrations / database update).
/// Lee la conexión de las variables de entorno POSTGRES_* o de ConnectionStrings__Comunicaciones.
/// </summary>
internal sealed class FabricaDeDiseno : IDesignTimeDbContextFactory<ComunicacionesDbContext>
{
    public ComunicacionesDbContext CreateDbContext(string[] args)
    {
        var configuracion = new ConfigurationBuilder().AddEnvironmentVariables().Build();

        // Para generar migraciones no hace falta una base real; para aplicarlas sí.
        var cadena = configuracion["POSTGRES_HOST"] is null && configuracion.GetConnectionString(CadenaDeConexion.Nombre) is null
            ? "Host=localhost;Database=comunicaciones_diseno"
            : CadenaDeConexion.Desde(configuracion);

        var opciones = new DbContextOptionsBuilder<ComunicacionesDbContext>()
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", ComunicacionesDbContext.Esquema))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new ComunicacionesDbContext(opciones);
    }
}

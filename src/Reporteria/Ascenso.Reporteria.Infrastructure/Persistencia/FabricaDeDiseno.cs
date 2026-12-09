using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Reporteria.Infrastructure.Persistencia;

/// <summary>
/// Fábrica usada por las herramientas de EF Core (dotnet ef migrations / database update).
/// Lee la conexión de las variables de entorno POSTGRES_* o de ConnectionStrings__Reporteria.
/// </summary>
internal sealed class FabricaDeDiseno : IDesignTimeDbContextFactory<ReporteriaDbContext>
{
    public ReporteriaDbContext CreateDbContext(string[] args)
    {
        var configuracion = new ConfigurationBuilder().AddEnvironmentVariables().Build();

        // Para generar migraciones no hace falta una base real; para aplicarlas sí.
        var cadena = configuracion["POSTGRES_HOST"] is null && configuracion.GetConnectionString(CadenaDeConexion.Nombre) is null
            ? "Host=localhost;Database=reporteria_diseno"
            : CadenaDeConexion.Desde(configuracion);

        var opciones = new DbContextOptionsBuilder<ReporteriaDbContext>()
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", ReporteriaDbContext.Esquema))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new ReporteriaDbContext(opciones);
    }
}

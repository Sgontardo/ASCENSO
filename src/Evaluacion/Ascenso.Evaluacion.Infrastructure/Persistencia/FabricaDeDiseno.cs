using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Evaluacion.Infrastructure.Persistencia;

/// <summary>
/// Fábrica usada por las herramientas de EF Core (dotnet ef migrations / database update).
/// Lee la conexión de las variables de entorno POSTGRES_* o de ConnectionStrings__Evaluacion.
/// </summary>
internal sealed class FabricaDeDiseno : IDesignTimeDbContextFactory<EvaluacionDbContext>
{
    public EvaluacionDbContext CreateDbContext(string[] args)
    {
        var configuracion = new ConfigurationBuilder().AddEnvironmentVariables().Build();

        // Para generar migraciones no hace falta una base real; para aplicarlas sí.
        var cadena = configuracion["POSTGRES_HOST"] is null && configuracion.GetConnectionString("Evaluacion") is null
            ? "Host=localhost;Database=evaluacion_diseno"
            : CadenaDeConexion.Desde(configuracion);

        var opciones = new DbContextOptionsBuilder<EvaluacionDbContext>()
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", EvaluacionDbContext.Esquema))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new EvaluacionDbContext(opciones);
    }
}

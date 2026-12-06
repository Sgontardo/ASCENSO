using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Administracion.Infrastructure.Persistencia;

/// <summary>
/// Fábrica usada por las herramientas de EF Core (dotnet ef migrations / database update).
/// Lee la conexión de las variables de entorno POSTGRES_* o de ConnectionStrings__Administracion.
/// </summary>
internal sealed class FabricaDeDiseno : IDesignTimeDbContextFactory<AdministracionDbContext>
{
    public AdministracionDbContext CreateDbContext(string[] args)
    {
        var configuracion = new ConfigurationBuilder().AddEnvironmentVariables().Build();

        // Para generar migraciones no hace falta una base real; para aplicarlas sí.
        var cadena = configuracion["POSTGRES_HOST"] is null && configuracion.GetConnectionString(CadenaDeConexion.Nombre) is null
            ? "Host=localhost;Database=administracion_diseno"
            : CadenaDeConexion.Desde(configuracion);

        var opciones = new DbContextOptionsBuilder<AdministracionDbContext>()
            .UseNpgsql(cadena, npgsql => npgsql.MigrationsHistoryTable("__historial_migraciones", AdministracionDbContext.Esquema))
            .UseSnakeCaseNamingConvention()
            .Options;

        return new AdministracionDbContext(opciones);
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Programas.Infrastructure.Persistence;

/// <summary>
/// Fábrica usada por las herramientas de EF Core (dotnet ef migrations / database update).
/// Lee la conexión de las variables POSTGRES_* o de ConnectionStrings__Programas.
/// </summary>
internal sealed class FabricaDeDiseno : IDesignTimeDbContextFactory<BecasDbContext>
{
    public BecasDbContext CreateDbContext(string[] args)
    {
        var configuracion = new ConfigurationBuilder().AddEnvironmentVariables().Build();

        // Para generar migraciones no hace falta una base real; para aplicarlas sí.
        var cadena = configuracion["POSTGRES_HOST"] is null && configuracion.GetConnectionString(CadenaDeConexion.Nombre) is null
            ? "Host=localhost;Database=programas_diseno"
            : CadenaDeConexion.Desde(configuracion);

        return new BecasDbContext(BecasDbContext.Opciones(new DbContextOptionsBuilder<BecasDbContext>(), cadena).Options);
    }
}

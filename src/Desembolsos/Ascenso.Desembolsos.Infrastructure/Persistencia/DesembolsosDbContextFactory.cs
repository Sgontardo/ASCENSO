using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

/// <summary>
/// Fábrica para design-time (dotnet ef migrations / database update).
/// Toma la conexión de POSTGRES_* (o ConnectionStrings__Desembolsos) sin credenciales en código.
/// </summary>
public sealed class DesembolsosDbContextFactory : IDesignTimeDbContextFactory<DesembolsosDbContext>
{
    public DesembolsosDbContext CreateDbContext(string[] args)
    {
        var configuracion = new ConfigurationBuilder().AddEnvironmentVariables().Build();

        var cs = configuracion["POSTGRES_HOST"] is null && configuracion.GetConnectionString("Desembolsos") is null
            ? "Host=localhost;Database=desembolsos_diseno"
            : CadenaDeConexion.Desde(configuracion);

        var opciones = new DbContextOptionsBuilder<DesembolsosDbContext>();
        opciones.ConfigurarDesembolsos(cs);

        return new DesembolsosDbContext(opciones.Options);
    }
}

using Microsoft.EntityFrameworkCore;

namespace Ascenso.Desembolsos.Infrastructure.Persistencia;

public static class OpcionesDeBaseDeDatos
{
    public static DbContextOptionsBuilder ConfigurarDesembolsos(
        this DbContextOptionsBuilder opciones, string cadenaDeConexion) =>
        opciones
            .UseNpgsql(cadenaDeConexion, o => o.MigrationsHistoryTable("__ef_migrations", DesembolsosDbContext.Esquema))
            .UseSnakeCaseNamingConvention();
}

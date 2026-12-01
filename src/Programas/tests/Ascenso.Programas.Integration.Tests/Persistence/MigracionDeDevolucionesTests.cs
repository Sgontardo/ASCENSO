using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

namespace Ascenso.Programas.Integration.Tests.Persistence;

[Collection(ColeccionPostgreSql.Nombre)]
public sealed class MigracionDeDevolucionesTests
{
    [Fact]
    public async Task ActualizarDesdeElHistorialOriginal_ConservaLosSaldosPublicados()
    {
        var baseTemporal = new BaseDeDatosFixture();
        try
        {
            await baseTemporal.InitializeAsync();
            await using var db = new BecasDbContext(baseTemporal.Opciones);
            var migrador = db.GetService<IMigrator>();
            await migrador.MigrateAsync("20261128202234_Hu39HistorialDeBecas");
            var becaId = Guid.NewGuid();
            var hora = DateTimeOffset.UtcNow;

            await db.Database.ExecuteSqlInterpolatedAsync($"""
                INSERT INTO programas.historial_desembolsos (desembolso_id, beca_id, monto, devuelto, registrado_en)
                VALUES ({Guid.NewGuid()}, {becaId}, 600, true, {hora}),
                       ({Guid.NewGuid()}, {becaId}, 300, false, {hora})
                """);

            await migrador.MigrateAsync();

            var filas = await db.HistorialDesembolsos.AsNoTracking().Where(d => d.BecaId == becaId).ToListAsync();
            filas.Select(d => (d.Monto, d.MontoDevuelto)).Should().BeEquivalentTo(new[] { (600m, 600m), (300m, 0m) });
        }
        finally
        {
            await baseTemporal.DisposeAsync();
        }
    }
}

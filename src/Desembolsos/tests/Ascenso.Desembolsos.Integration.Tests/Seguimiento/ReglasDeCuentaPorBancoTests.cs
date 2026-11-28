using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;

namespace Ascenso.Desembolsos.Integration.Tests.Seguimiento;

[Collection(PostgresCollection.Nombre)]
public class ReglasDeCuentaPorBancoTests
{
    private readonly PostgresFixture _pg;

    public ReglasDeCuentaPorBancoTests(PostgresFixture pg) => _pg = pg;

    private ReglasDeCuentaPorBanco Crear(out DesembolsosDbContext db)
    {
        db = _pg.CrearContexto();
        return new ReglasDeCuentaPorBanco(db);
    }

    [Fact]
    public async Task Devuelve_la_regla_sembrada_de_Banco_Uno()
    {
        var reglas = Crear(out var db);
        await using var _ = db;

        var regla = await reglas.ObtenerAsync("Banco Uno", CancellationToken.None);

        regla.Should().NotBeNull();
        regla!.Longitud.Should().Be(20);
        regla.Patron.Should().BeNull();
    }

    [Fact]
    public async Task La_busqueda_ignora_mayusculas_y_espacios_en_los_extremos()
    {
        var reglas = Crear(out var db);
        await using var _ = db;

        var regla = await reglas.ObtenerAsync("  banco UNO ", CancellationToken.None);

        regla.Should().NotBeNull();
    }

    [Fact]
    public async Task Devuelve_longitud_y_patron_configurados()
    {
        var banco = $"Banco Prueba {Guid.NewGuid():N}";
        await using (var escritura = _pg.CrearContexto())
        {
            escritura.ReglasDeCuenta.Add(new ReglaDeCuentaFila { Banco = banco, Longitud = 16, PatronRegex = "^5" });
            await escritura.SaveChangesAsync();
        }

        var reglas = Crear(out var db);
        await using var _ = db;
        var regla = await reglas.ObtenerAsync(banco, CancellationToken.None);

        regla.Should().Be(new Ascenso.Desembolsos.Domain.DatosDePago.ReglaDeCuenta(16, "^5"));
    }

    [Fact]
    public async Task Banco_sin_regla_devuelve_null()
    {
        var reglas = Crear(out var db);
        await using var _ = db;

        (await reglas.ObtenerAsync("Banco Que No Existe", CancellationToken.None)).Should().BeNull();
    }
}

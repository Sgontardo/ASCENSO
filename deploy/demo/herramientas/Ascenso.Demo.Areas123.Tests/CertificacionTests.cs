using Ascenso.Postulaciones.Domain.Postulaciones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Demo.Areas123.Tests;

public sealed class CatalogoCertificacionTests
{
    [Fact]
    public void Lotes_NoCompartenIdentificadores_YLosTemporizadosSonOptativos()
    {
        var normales = EscenariosCertificacion.Seleccionar(1, false, false);
        normales.Should().OnlyContain(c => c.Area == "A1" && !c.Temporizado);
        var todos = EscenariosCertificacion.Seleccionar(1, true, true);
        todos.Should().HaveCount(23);
        todos.Count(c => c.Temporizado).Should().Be(3);

        var ids = Enumerable.Range(1,99)
            .SelectMany(l => todos.SelectMany(c => Enumerable.Range(0,7)
                .Select(s => EscenariosCertificacion.Id(l,c,s)))).ToArray();
        ids.Should().OnlyHaveUniqueItems();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public void LoteFueraDeRango_Rechazado(int lote) =>
        Assert.Throws<ArgumentOutOfRangeException>(() => EscenariosCertificacion.Seleccionar(lote,false,false));
}

// Fixture propio por clase: estos ensayos no alteran el estado de la semilla base de otras pruebas.
[Collection("Cifrado de Programas")]
public sealed class CertificacionPostgresTests(PostgresAreas123Fixture fixture) : IClassFixture<PostgresAreas123Fixture>
{
    [Fact]
    public async Task Sembrar_Verificar_Repetir_YCrearOtroLote_ConservaExpedientes()
    {
        var casos = EscenariosCertificacion.Seleccionar(1,true,true);
        await EscenariosCertificacion.EjecutarAsync(fixture.Cadenas,fixture.Contexto,1,true,true,false);
        await EscenariosCertificacion.EjecutarAsync(fixture.Cadenas,fixture.Contexto,1,true,true,true);
        await using var db = fixture.Contexto.CrearContextoPostulacion(fixture.Cadenas.Postulacion);
        await using var evaluacion = fixture.Contexto.CrearContextoEvaluacion(fixture.Cadenas.Evaluacion);
        var cierre = casos.Single(c => c.N == 21);
        var cicloId = EscenariosCertificacion.Id(1, cierre, 2);
        var asignaciones = await evaluacion.Evaluaciones.AsNoTracking()
            .Where(e => e.CicloId == new Ascenso.Evaluacion.Domain.Comun.CicloId(cicloId)).ToListAsync();
        var postulacionesDelCiclo = await db.Postulaciones.Where(p => p.CicloId == cicloId).Select(p => p.Id).ToListAsync();
        asignaciones.Should().HaveCount(8).And.OnlyContain(e => e.Puntaje != null);
        asignaciones.Select(e => e.PostulacionId.Valor).Distinct().Should().BeEquivalentTo(postulacionesDelCiclo);
        var retiro = casos.Single(c => c.N == 3);
        var id = EscenariosCertificacion.Id(1,retiro,3);
        var expediente = await db.Postulaciones.SingleAsync(p => p.Id == id);
        expediente.Estado = EstadoPostulacion.Retirada;
        await db.SaveChangesAsync();
        var total = await db.Postulaciones.CountAsync();
        await EscenariosCertificacion.EjecutarAsync(fixture.Cadenas,fixture.Contexto,1,true,true,false);
        await EscenariosCertificacion.EjecutarAsync(fixture.Cadenas,fixture.Contexto,1,true,true,true);
        db.ChangeTracker.Clear();
        (await db.Postulaciones.CountAsync()).Should().Be(total);
        (await db.Postulaciones.SingleAsync(p => p.Id == id)).Estado.Should().Be(EstadoPostulacion.Retirada);
        await EscenariosCertificacion.EjecutarAsync(fixture.Cadenas,fixture.Contexto,2,false,false,false);
        (await db.Postulaciones.AnyAsync(p => p.Id == EscenariosCertificacion.Id(2,retiro,3))).Should().BeTrue();
        (await db.Postulaciones.SingleAsync(p => p.Id == id)).Estado.Should().Be(EstadoPostulacion.Retirada);
    }
}

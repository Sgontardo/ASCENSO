using Ascenso.Programas.Domain.Ofertas;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Universidades;
using Ascenso.Programas.Infrastructure.Persistence;
using Ascenso.Programas.Integration.Tests.Apoyo;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Ascenso.Programas.Integration.Tests.Persistence;

/// <summary>HU-34 tarea 4.1: índice único parcial (INV-OFE-02) y limpieza del contexto al revertir (design decisión 4).</summary>
[Collection(ColeccionPostgreSql.Nombre)]
public class PersistenciaOfertasTests : IAsyncLifetime
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 28, 15, 0, 0, TimeSpan.Zero);
    private readonly BaseDeDatosFixture _bd;

    public PersistenciaOfertasTests(BaseDeDatosFixture bd) => _bd = bd;

    public Task InitializeAsync() => _bd.LimpiarAsync();
    public Task DisposeAsync() => Task.CompletedTask;

    private BecasDbContext Contexto() => new(_bd.Opciones);

    private static OfertaDeBeca Oferta(Guid postulacion) => OfertaDeBeca.Emitir(Guid.NewGuid(),
        new DatosDeOferta(postulacion, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), OrigenDeOferta.Ranking),
        TipoCobertura.Total, 1_200m, Dinero.Crear(1_200m).Valor, 4, ["Promedio mínimo: 15"], false, 10,
        ReferenciaDeArchivo.Crear("cartas/p/o.pdf", "application/pdf", 100).Valor, Guid.NewGuid(), Ahora).Valor;

    [Fact]
    public async Task OfertaGuardada_SeRecuperaConSusCopias()
    {
        var postulacion = Guid.NewGuid();
        var oferta = Oferta(postulacion);
        await using (var ctx = Contexto())
        {
            ctx.Ofertas.Add(oferta);
            await ctx.SaveChangesAsync();
        }

        await using var lectura = Contexto();
        var leida = await lectura.Ofertas.AsNoTracking().SingleAsync(o => o.Id == oferta.Id);
        (leida.Estado, leida.MontoPorPeriodo.Valor, leida.Carta.Ruta, leida.FechaLimiteDeRespuesta).Should()
            .Be((EstadoOferta.Emitida, 1_200m, "cartas/p/o.pdf", oferta.FechaLimiteDeRespuesta));
        leida.Condiciones.Should().Equal("Promedio mínimo: 15");
    }

    [Fact]
    public async Task INVOFE02_DosOfertasEmitidasParaLaMismaPostulacion_LaRechazaElIndice()
    {
        var postulacion = Guid.NewGuid();
        await using (var ctx = Contexto())
        {
            ctx.Ofertas.Add(Oferta(postulacion));
            await ctx.SaveChangesAsync();
        }

        await using var otro = Contexto();
        otro.Ofertas.Add(Oferta(postulacion));
        var guardar = () => otro.SaveChangesAsync();

        (await guardar.Should().ThrowAsync<DbUpdateException>()).Which.InnerException.Should().BeOfType<PostgresException>()
            .Which.ConstraintName.Should().Be(BecasDbContext.IndiceOfertaVigentePorPostulacion);
    }

    [Fact]
    public async Task UnaOfertaNoVigente_NoImpideOtra()
    {
        var postulacion = Guid.NewGuid();
        await using (var ctx = Contexto())
        {
            ctx.Ofertas.Add(Oferta(postulacion));
            await ctx.SaveChangesAsync();
            await ctx.Database.ExecuteSqlInterpolatedAsync($"UPDATE programas.ofertas_de_beca SET estado = 'Expirada' WHERE postulacion_id = {postulacion}");
        }

        await using var otro = Contexto();
        otro.Ofertas.Add(Oferta(postulacion));
        await otro.SaveChangesAsync();

        (await otro.Ofertas.CountAsync(o => o.PostulacionId == postulacion)).Should().Be(2);
    }

    [Fact]
    public async Task AlRevertir_ElContextoNoConservaLoRastreado()
    {
        await using var ctx = Contexto();
        var uow = new UnitOfWork(ctx);
        await using (var tx = await uow.BeginAsync())
        {
            ctx.Ofertas.Add(Oferta(Guid.NewGuid()));
            await tx.RollbackAsync();
        }

        ctx.ChangeTracker.Entries().Should().BeEmpty();
        await ctx.SaveChangesAsync();
        (await ctx.Ofertas.CountAsync()).Should().Be(0);
    }
}

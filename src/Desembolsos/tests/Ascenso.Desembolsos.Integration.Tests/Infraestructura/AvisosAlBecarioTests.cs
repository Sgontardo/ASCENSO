using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public class AvisosAlBecarioTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 2, 20, 15, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly PostgresFixture _pg;

    public AvisosAlBecarioTests(PostgresFixture pg) => _pg = pg;

    private AvisosAlBecario Crear()
    {
        var servicios = new ServiceCollection();
        servicios.AddDbContext<DesembolsosDbContext>(o => o.ConfigurarDesembolsos(_pg.CadenaDeConexion));
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        return new AvisosAlBecario(servicios.BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), reloj);
    }

    [Fact]
    public async Task El_aviso_queda_en_el_outbox_sin_bitacora()
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();

        await Crear().SolicitarRegistroDeDatosDePagoAsync(beca, becario, Ct);

        await using var db = _pg.CrearContexto();
        var mensajes = await db.Outbox.AsNoTracking()
            .Where(o => o.TipoEvento == nameof(BecarioDebeRegistrarDatosDePago))
            .ToListAsync(Ct);
        var mensaje = mensajes.Single(o => o.PayloadJson.Contains(beca.Valor.ToString()));
        mensaje.ProcesadoEn.Should().BeNull();
        mensaje.CreadoEn.Should().Be(Ahora);
        (await db.Bitacora.AnyAsync(b => b.BecarioId == becario.Valor, Ct)).Should().BeFalse();
    }

    [Fact]
    public async Task El_aviso_sobrevive_aunque_la_transaccion_del_comando_se_revierta()
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();

        // Simula TransaccionBehavior: transacción del comando abierta en otro contexto y luego revertida.
        await using (var contextoDelComando = _pg.CrearContexto())
        {
            await using var transaccion = await contextoDelComando.Database.BeginTransactionAsync(Ct);
            await Crear().SolicitarRegistroDeDatosDePagoAsync(beca, becario, Ct);
            await transaccion.RollbackAsync(Ct);
        }

        await using var db = _pg.CrearContexto();
        var mensajes = await db.Outbox.AsNoTracking()
            .Where(o => o.TipoEvento == nameof(BecarioDebeRegistrarDatosDePago))
            .ToListAsync(Ct);
        mensajes.Should().Contain(o => o.PayloadJson.Contains(beca.Valor.ToString()));
    }
}

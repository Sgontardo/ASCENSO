using System.Collections.Concurrent;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Mensajeria;

internal sealed class PublicadorFalso : IPublicadorDeIntegracion
{
    private int _llamadas;
    public int Llamadas => _llamadas;
    public ConcurrentBag<Guid> Publicados { get; } = new();
    public Func<OutboxFila, Task>? Comportamiento { get; set; }

    public async Task Publicar(OutboxFila mensaje, CancellationToken ct = default)
    {
        Interlocked.Increment(ref _llamadas);
        Publicados.Add(mensaje.Id);
        if (Comportamiento is not null)
            await Comportamiento(mensaje);
    }
}

[Collection(PostgresCollection.Nombre)]
public class DespachadorDeOutboxTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 11, 27, 15, 0, 0, TimeSpan.Zero);
    private static readonly CancellationToken Ct = CancellationToken.None;

    private readonly PostgresFixture _pg;
    private readonly PublicadorFalso _publicador = new();
    private readonly DespachadorDeOutbox _despachador;

    public DespachadorDeOutboxTests(PostgresFixture pg)
    {
        _pg = pg;
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);

        var servicios = new ServiceCollection();
        servicios.AddDbContext<DesembolsosDbContext>(o => o.ConfigurarDesembolsos(pg.CadenaDeConexion));
        servicios.AddSingleton<IPublicadorDeIntegracion>(_publicador);
        servicios.AddSingleton(reloj);
        var sp = servicios.BuildServiceProvider();

        _despachador = new DespachadorDeOutbox(
            sp.GetRequiredService<IServiceScopeFactory>(), NullLogger<DespachadorDeOutbox>.Instance);
    }

    private async Task<Guid> Sembrar(int intentos = 0, DateTimeOffset? procesadoEn = null)
    {
        var id = Guid.NewGuid();
        await using var db = _pg.CrearContexto();
        db.Outbox.Add(new OutboxFila
        {
            Id = id, TipoEvento = "DatosDePagoRegistrados",
            PayloadJson = "{\"ultimosCuatro\":\"7891\"}", CreadoEn = Ahora,
            Intentos = intentos, ProcesadoEn = procesadoEn
        });
        await db.SaveChangesAsync(Ct);
        return id;
    }

    private async Task<OutboxFila> Leer(Guid id)
    {
        await using var db = _pg.CrearContexto();
        return await db.Outbox.AsNoTracking().SingleAsync(x => x.Id == id, Ct);
    }

    [Fact]
    public async Task Publica_el_mensaje_lo_marca_procesado_y_lo_registra_en_eventos_procesados()
    {
        var id = await Sembrar();

        (await _despachador.ProcesarAsync(id, Ct)).Should().BeTrue();

        _publicador.Publicados.Should().ContainSingle(x => x == id);
        (await Leer(id)).ProcesadoEn.Should().Be(Ahora);

        await using var db = _pg.CrearContexto();
        (await db.EventosProcesados.AnyAsync(
            x => x.EventoId == id && x.Manejador == DespachadorDeOutbox.ManejadorDeDespacho, Ct)).Should().BeTrue();
    }

    [Fact]
    public async Task Dos_despachadores_a_la_vez_entregan_el_mensaje_una_sola_vez()
    {
        var id = await Sembrar();
        _publicador.Comportamiento = _ => Task.Delay(300);

        await Task.WhenAll(
            Task.Run(() => _despachador.ProcesarAsync(id, Ct)),
            Task.Run(() => _despachador.ProcesarAsync(id, Ct)));

        _publicador.Publicados.Count(x => x == id).Should().Be(1);
        (await Leer(id)).ProcesadoEn.Should().NotBeNull();
    }

    [Fact]
    public async Task Un_mensaje_ya_procesado_no_se_vuelve_a_publicar()
    {
        var id = await Sembrar(procesadoEn: Ahora);

        (await _despachador.ProcesarAsync(id, Ct)).Should().BeTrue();

        _publicador.Llamadas.Should().Be(0);
    }

    [Fact]
    public async Task Falla_de_publicacion_registra_el_intento_y_el_siguiente_ciclo_lo_entrega()
    {
        var id = await Sembrar();
        _publicador.Comportamiento = _ => throw new HttpRequestException("Área 6 caída");

        (await _despachador.ProcesarAsync(id, Ct)).Should().BeFalse();

        var fallido = await Leer(id);
        fallido.ProcesadoEn.Should().BeNull();
        fallido.Intentos.Should().Be(1);
        fallido.UltimoError.Should().Contain("Área 6 caída");

        _publicador.Comportamiento = null;
        (await _despachador.ProcesarAsync(id, Ct)).Should().BeTrue();

        var entregado = await Leer(id);
        entregado.ProcesadoEn.Should().Be(Ahora);
        entregado.Intentos.Should().Be(1);
    }

    [Fact]
    public async Task Los_mensajes_con_el_maximo_de_intentos_no_se_toman()
    {
        var agotado = await Sembrar(intentos: DespachadorDeOutbox.MaximoDeIntentos);

        await _despachador.ProcesarPendientesAsync(1000, Ct);

        _publicador.Publicados.Should().NotContain(agotado);
    }

    [Fact]
    public async Task ProcesarPendientes_entrega_todos_los_pendientes()
    {
        var ids = new[] { await Sembrar(), await Sembrar(), await Sembrar() };

        var procesados = await _despachador.ProcesarPendientesAsync(1000, Ct);

        procesados.Should().BeGreaterThanOrEqualTo(3);
        foreach (var id in ids)
            (await Leer(id)).ProcesadoEn.Should().NotBeNull();
    }
}

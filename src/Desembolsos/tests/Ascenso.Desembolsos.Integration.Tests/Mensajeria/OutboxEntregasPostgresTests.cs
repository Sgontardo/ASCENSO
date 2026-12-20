using System.Net;
using System.Net.Http.Json;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Infraestructura;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using NSubstitute;
using Xunit;

namespace Ascenso.Desembolsos.Integration.Tests.Mensajeria;

[Collection(PostgresCollection.Nombre)]
public sealed class OutboxEntregasPostgresTests(PostgresFixture pg)
{
    [Fact]
    public async Task Reserva_vencida_se_recupera_y_el_envio_no_retiene_transaccion()
    {
        var id = Guid.NewGuid();
        await using var db = pg.CrearContexto();
        db.Outbox.Add(new OutboxFila { Id = id, TipoEvento = "PruebaReserva",
            CreadoEn = DateTimeOffset.UtcNow, ReservadoHasta = DateTimeOffset.UtcNow.AddMinutes(-1),
            ReservaId = Guid.NewGuid() });
        await db.SaveChangesAsync();

        var services = new ServiceCollection();
        services.AddScoped(_ => pg.CrearContexto());
        services.AddSingleton(Substitute.For<IReloj>());
        var inicio = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var fin = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var envios = 0;
        services.AddScoped<IPublicadorDeIntegracion>(sp =>
        {
            var publicador = Substitute.For<IPublicadorDeIntegracion>();
            publicador.Publicar(Arg.Any<OutboxFila>(), Arg.Any<CancellationToken>()).Returns(_ =>
            {
                Assert.Null(sp.GetRequiredService<DesembolsosDbContext>().Database.CurrentTransaction);
                Interlocked.Increment(ref envios);
                inicio.TrySetResult();
                return fin.Task;
            });
            return publicador;
        });
        await using var proveedor = services.BuildServiceProvider();
        var trabajo = new DespachadorDeOutbox(proveedor.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<DespachadorDeOutbox>.Instance);
        var primero = trabajo.ProcesarAsync(id);
        try
        {
            await inicio.Task.WaitAsync(TimeSpan.FromSeconds(10));
            await trabajo.ProcesarAsync(id).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(1, envios);
        }
        finally { fin.TrySetResult(); }
        Assert.True(await primero);
        var fila = await db.Outbox.AsNoTracking().SingleAsync(x => x.Id == id);
        Assert.Null(fila.ReservaId);
        Assert.NotNull(fila.ProcesadoEn);
    }

    [Fact]
    public async Task Despachador_no_bloquea_insercion_en_outbox_entregas()
    {
        var mensajeId = Guid.NewGuid();
        var llamadas = new List<string>();
        var fallarSegundo = true;
        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(DateTimeOffset.UtcNow);

        await using (var db = pg.CrearContexto())
        {
            db.Outbox.Add(new OutboxFila
            {
                Id = mensajeId,
                TipoEvento = "DesembolsoPagado",
                PayloadJson = "{\"desembolsoId\":\"00000000-0000-0000-0000-000000000001\"}",
                CreadoEn = DateTimeOffset.UtcNow
            });
            await db.SaveChangesAsync();
        }

        var services = new ServiceCollection();
        services.AddDbContext<DesembolsosDbContext>(o => o.UseNpgsql(pg.CadenaDeConexion).UseSnakeCaseNamingConvention());
        services.AddSingleton(reloj);
        services.AddSingleton<IEntregasDeOutbox, EntregasDeOutboxRepository>();
        services.AddScoped<IPublicadorDeIntegracion>(sp =>
        {
            var handler = new HandlerPrueba(req =>
            {
                var uri = req.RequestUri!.AbsoluteUri;
                llamadas.Add(uri);
                return uri.Contains("destino-b") && fallarSegundo
                    ? new HttpResponseMessage(HttpStatusCode.InternalServerError)
                    : new HttpResponseMessage(HttpStatusCode.OK);
            });
            return new PublicadorDeIntegracionHttp(
                new HttpClient(handler),
                [new Uri("http://destino-a.local/eventos"), new Uri("http://destino-b.local/eventos")],
                sp.GetRequiredService<IEntregasDeOutbox>());
        });

        await using var sp = services.BuildServiceProvider();
        var despachador = new DespachadorDeOutbox(
            sp.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<DespachadorDeOutbox>.Instance);

        // 1. Primer intento: destino-a entrega (persiste en outbox_entregas sin deadlock), destino-b falla.
        (await despachador.ProcesarAsync(mensajeId)).Should().BeFalse();

        // 2. Segundo intento: destino-a NO se duplica, destino-b entrega y el mensaje queda procesado.
        fallarSegundo = false;
        (await despachador.ProcesarAsync(mensajeId)).Should().BeTrue();

        llamadas.Should().Equal(
            "http://destino-a.local/eventos",
            "http://destino-b.local/eventos",
            "http://destino-b.local/eventos");

        await using var verificacion = pg.CrearContexto();
        var entregas = await verificacion.OutboxEntregas
            .Where(e => e.OutboxId == mensajeId)
            .OrderBy(e => e.Destino)
            .ToListAsync();
        entregas.Should().HaveCount(2);
        entregas.Should().OnlyContain(e => e.Estado == OutboxEntregaFila.EstadoEntregado);
    }

    [Fact]
    public async Task ReenviarPendientesParaProgramas_filtra_jsonb_sin_estancarse_y_sin_duplicar()
    {
        var baseTime = new DateTimeOffset(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var pagadoId = Guid.NewGuid();
        var devueltoId = Guid.NewGuid();
        var cerradoId = Guid.NewGuid();
        var noElegibles = new List<Guid>(55);
        var destinoProgramas = $"http://programas-{Guid.NewGuid():N}.local/internos/eventos";
        var enviados = new List<Guid>();

        await using (var db = pg.CrearContexto())
        {
            // Más de 50 cancelaciones no elegibles (Revocacion / Conclusion) más antiguas que los elegibles.
            for (var i = 0; i < 55; i++)
            {
                var id = Guid.NewGuid();
                noElegibles.Add(id);
                db.Outbox.Add(new OutboxFila
                {
                    Id = id,
                    TipoEvento = nameof(DesembolsoCancelado),
                    PayloadJson = i % 2 == 0 ? """{"causa":"Revocacion"}""" : """{"causa":"Conclusion"}""",
                    CreadoEn = baseTime.AddSeconds(i),
                    ProcesadoEn = baseTime.AddSeconds(i + 1)
                });
            }
            db.Outbox.Add(new OutboxFila
            {
                Id = pagadoId,
                TipoEvento = nameof(DesembolsoPagado),
                PayloadJson = """{"monto":100}""",
                CreadoEn = baseTime.AddSeconds(60),
                ProcesadoEn = baseTime.AddSeconds(61)
            });
            db.Outbox.Add(new OutboxFila
            {
                Id = devueltoId,
                TipoEvento = nameof(DesembolsoDevuelto),
                PayloadJson = """{"monto":50}""",
                CreadoEn = baseTime.AddSeconds(62),
                ProcesadoEn = baseTime.AddSeconds(63)
            });
            db.Outbox.Add(new OutboxFila
            {
                Id = cerradoId,
                TipoEvento = nameof(DesembolsoCancelado),
                PayloadJson = """{"causa":"PeriodoCerrado","monto":75}""",
                CreadoEn = baseTime.AddSeconds(64),
                ProcesadoEn = baseTime.AddSeconds(65)
            });
            await db.SaveChangesAsync();
        }

        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["DESEMBOLSOS_PROGRAMAS_EVENTOS_URL"] = destinoProgramas,
            ["KEYCLOAK_URL"] = "http://keycloak.local",
            ["KEYCLOAK_REALM"] = "ascenso",
            ["DESEMBOLSOS_PROGRAMAS_CLIENT_ID"] = "desembolsos-programas",
            ["DESEMBOLSOS_PROGRAMAS_CLIENT_SECRET"] = "secreto"
        }).Build();

        var handler = new HandlerPruebaAsync(async (req, ct) =>
        {
            var uri = req.RequestUri!.AbsoluteUri;
            if (uri.Contains("/protocol/openid-connect/token"))
                return new HttpResponseMessage(HttpStatusCode.OK)
                {
                    Content = JsonContent.Create(new { access_token = "jwt-programas", expires_in = 300 })
                };
            var body = await req.Content!.ReadAsStringAsync(ct);
            using var doc = System.Text.Json.JsonDocument.Parse(body);
            enviados.Add(doc.RootElement.GetProperty("eventoId").GetGuid());
            return new HttpResponseMessage(HttpStatusCode.OK);
        });

        var factory = Substitute.For<IHttpClientFactory>();
        factory.CreateClient(Arg.Any<string>()).Returns(_ => new HttpClient(handler, disposeHandler: false));

        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(DateTimeOffset.UtcNow);

        var services = new ServiceCollection();
        services.AddSingleton<IConfiguration>(config);
        services.AddSingleton(factory);
        services.AddSingleton(reloj);
        services.AddDbContext<DesembolsosDbContext>(o => o.UseNpgsql(pg.CadenaDeConexion).UseSnakeCaseNamingConvention());
        services.AddSingleton<IEntregasDeOutbox, EntregasDeOutboxRepository>();
        services.AddScoped<IPublicadorDeIntegracion>(sp => new PublicadorParaProgramas(
            Substitute.For<IPublicadorDeIntegracion>(),
            factory,
            config,
            new Uri(destinoProgramas),
            NullLogger<PublicadorParaProgramas>.Instance,
            null,
            sp.GetRequiredService<IEntregasDeOutbox>()));

        await using var sp = services.BuildServiceProvider();
        var despachador = new DespachadorDeOutbox(
            sp.GetRequiredService<IServiceScopeFactory>(),
            NullLogger<DespachadorDeOutbox>.Instance);

        // Primera pasada: encuentra los 3 elegibles pese a las 55 cancelaciones anteriores.
        var reenviados1 = await despachador.ReenviarPendientesParaProgramasAsync(lote: 50);
        reenviados1.Should().BeGreaterThanOrEqualTo(3);
        enviados.Should().Contain([pagadoId, devueltoId, cerradoId]);
        enviados.Should().NotIntersectWith(noElegibles);
        var enviadosTrasPrimera = enviados.Count;

        // Segunda pasada: no duplica ninguno de los ya entregados.
        var reenviados2 = await despachador.ReenviarPendientesParaProgramasAsync(lote: 50);
        reenviados2.Should().Be(0);
        enviados.Should().HaveCount(enviadosTrasPrimera);
    }

    private sealed class HandlerPrueba(Func<HttpRequestMessage, HttpResponseMessage> fn) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            Task.FromResult(fn(request));
    }

    private sealed class HandlerPruebaAsync(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> fn) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct) =>
            fn(request, ct);
    }
}

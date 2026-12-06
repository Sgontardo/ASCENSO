using System.Collections.Concurrent;
using System.Net;
using System.Text.Json;
using Ascenso.Desembolsos.Application;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Application.Desembolsos;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure;
using Ascenso.Desembolsos.Infrastructure.Mensajeria;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using Ascenso.Desembolsos.Integration.Tests.Apoyo;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using NSubstitute;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

[Collection(PostgresCollection.Nombre)]
public class ResolucionBitacoraYOutboxTests
{
    private static readonly DateTimeOffset Ahora = new(2026, 3, 10, 15, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly FechaPago = new(2026, 3, 2);
    private static readonly DateOnly FechaEvento = new(2026, 3, 6);
    private static readonly DateOnly NuevaFecha = new(2026, 12, 15);
    private static readonly CancellationToken Ct = CancellationToken.None;
    private readonly PostgresFixture _pg;

    public ResolucionBitacoraYOutboxTests(PostgresFixture pg) => _pg = pg;

    private ServiceProvider CrearProveedor(
        UsuarioId actor,
        string? destinosEventos = null,
        INotificadorDeIncidenciasAlBecario? notificador = null,
        IPublicadorDeIntegracion? publicador = null)
    {
        var valores = new Dictionary<string, string?>
        {
            ["ConnectionStrings:Desembolsos"] = _pg.CadenaDeConexion,
            ["SEGUIMIENTO_SIMULADO"] = "true",
            ["AREA7_CALENDARIO_SIMULADO"] = "true",
            ["AREA3_PROGRAMAS_SIMULADO"] = "true",
            ["IDENTIDAD_SIMULADO"] = "true",
            ["Hangfire:Habilitado"] = "false"
        };
        if (destinosEventos is not null)
            valores[PublicadorDeIntegracionHttp.ClaveDestinos] = destinosEventos;

        var config = new ConfigurationBuilder().AddInMemoryCollection(valores).Build();

        var usuario = Substitute.For<IUsuarioActual>();
        usuario.UsuarioId.Returns(actor);
        usuario.Rol.Returns(RolesDeAscenso.AdministradorFinanciero);
        usuario.Tiene2FA.Returns(true);
        usuario.TieneRol(RolesDeAscenso.AdministradorFinanciero).Returns(true);

        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);

        var servicios = new ServiceCollection();
        servicios.AddLogging();
        servicios.AgregarAplicacion();
        servicios.AgregarInfraestructura(config, esDesarrollo: true);
        servicios.AddScoped(_ => usuario);
        servicios.Replace(ServiceDescriptor.Singleton(reloj));
        servicios.Replace(ServiceDescriptor.Singleton(ApoyoDePersistencia.Protector));
        if (notificador is not null)
            servicios.Replace(ServiceDescriptor.Scoped(_ => notificador));
        if (publicador is not null)
            servicios.Replace(ServiceDescriptor.Scoped(_ => publicador));

        return servicios.BuildServiceProvider();
    }

    private async Task<(BecaId Beca, BecarioId Becario, Guid ProgramaId, IReadOnlyList<DesembolsoId> Desembolsos)>
        SembrarCalendarioAsync(
            EstadoDeLaBeca estadoEnReplica = EstadoDeLaBeca.Activa,
            decimal montoAprobado = 1200m,
            params (decimal Monto, EstadoDesembolso Estado)[] cuotas)
    {
        var beca = BecaId.Nuevo();
        var becario = BecarioId.Nuevo();
        var programaId = Guid.NewGuid();
        var periodoCodigo = PeriodoAcademico.Crear("2026-1").Valor;
        var dest = Destinatario.ParaBecario(becario);

        var entidades = cuotas.Select((c, idx) =>
        {
            var pago = c.Estado == EstadoDesembolso.Pagado
                ? DatosDelPago.Crear(FechaPago, Dinero.Crear(c.Monto, "USD").Valor, "Transferencia", $"REF-{idx}", dest).Valor
                : null;
            DateTimeOffset? confirmadoEn = c.Estado == EstadoDesembolso.Pagado ? Ahora.AddDays(-5) : null;
            return Desembolso.Reconstituir(
                DesembolsoId.Nuevo(),
                Dinero.Crear(c.Monto, "USD").Valor,
                new DateOnly(2026, 3, 1).AddMonths(idx),
                dest,
                c.Estado,
                null,
                pago,
                confirmadoEn);
        }).ToList();

        var calendario = CalendarioDeDesembolsos.Reconstituir(
            CalendarioId.Nuevo(), beca, becario, periodoCodigo,
            ModalidadDePago.Mensual, Dinero.Crear(montoAprobado, "USD").Valor, entidades);

        await using var db = _pg.CrearContexto();
        await new BecasParaPagosRepository(db).AgregarAsync(
            new BecaParaPagos(
                beca, becario, programaId, UniversidadId.Nuevo(), estadoEnReplica,
                Dinero.Crear(montoAprobado, "USD").Valor, periodoCodigo, false, true, 1, Ahora),
            Ct);

        var reloj = Substitute.For<IReloj>();
        reloj.Ahora.Returns(Ahora);
        await new CalendarioDesembolsosRepository(db, new RegistroDeAgregados(), reloj)
            .AgregarAsync(calendario, Ct);

        await db.SaveChangesAsync(Ct);
        return (beca, becario, programaId, entidades.Select(e => e.Id).ToList());
    }

    // ── Tarea 3.2: Bitácora, Outbox y Reconstitución de las 4 operaciones ────

    [Fact]
    public async Task RegistrarFalla_y_Reprogramar_dejan_bitacora_y_outbox_y_reconstituyen_los_campos()
    {
        var actor = UsuarioId.Nuevo();
        var (beca, becario, _, ids) = await SembrarCalendarioAsync(
            EstadoDeLaBeca.Activa, 1200m, (300m, EstadoDesembolso.Programado));
        var programadoId = ids[0];

        await using var sp = CrearProveedor(actor);

        await using (var s1 = sp.CreateAsyncScope())
        {
            var r1 = await s1.ServiceProvider.GetRequiredService<ISender>().Send(
                new RegistrarFallaDeDesembolso(programadoId.Valor, FechaEvento, "Cuenta bloqueada"), Ct);
            r1.EsExito.Should().BeTrue();
        }

        Guid nuevoId;
        await using (var s2 = sp.CreateAsyncScope())
        {
            var r2 = await s2.ServiceProvider.GetRequiredService<ISender>().Send(
                new ReprogramarDesembolso(programadoId.Valor, NuevaFecha), Ct);
            r2.EsExito.Should().BeTrue();
            nuevoId = r2.Valor.Nuevo!.Id;
        }

        await using var lectura = _pg.CrearContexto();

        var bitacoraFalla = await lectura.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == becario.Valor && b.Evento == nameof(DesembolsoFallido), Ct);
        bitacoraFalla.ActorId.Should().Be(actor.Valor);
        bitacoraFalla.OcurridoEn.Should().Be(Ahora);

        var outboxFalla = await lectura.Outbox.AsNoTracking().SingleAsync(o => o.Id == bitacoraFalla.Id, Ct);
        outboxFalla.TipoEvento.Should().Be(nameof(DesembolsoFallido));
        using (var doc = JsonDocument.Parse(outboxFalla.PayloadJson))
        {
            doc.RootElement.GetProperty("becaId").GetGuid().Should().Be(beca.Valor);
            doc.RootElement.GetProperty("desembolsoId").GetGuid().Should().Be(programadoId.Valor);
            doc.RootElement.GetProperty("motivo").GetString().Should().Be("Cuenta bloqueada");
            doc.RootElement.GetProperty("accionEsperada").GetString()
                .Should().Be(AccionesDeNotificacion.VerificarDatosDePago);
        }

        var bitacoraReprog = await lectura.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == becario.Valor && b.Evento == nameof(DesembolsoReprogramado), Ct);
        var outboxReprog = await lectura.Outbox.AsNoTracking().SingleAsync(o => o.Id == bitacoraReprog.Id, Ct);
        outboxReprog.TipoEvento.Should().Be(nameof(DesembolsoReprogramado));
        using (var doc = JsonDocument.Parse(outboxReprog.PayloadJson))
        {
            doc.RootElement.GetProperty("desembolsoId").GetGuid().Should().Be(nuevoId);
            doc.RootElement.GetProperty("desembolsoOrigenId").GetGuid().Should().Be(programadoId.Valor);
            doc.RootElement.GetProperty("monto").GetDecimal().Should().Be(300m);
            doc.RootElement.GetProperty("estado").GetString().Should().Be("Programado");
        }

        // Verificar reconstitución completa desde PostgreSQL.
        var repo = new CalendarioDesembolsosRepository(lectura, new RegistroDeAgregados(), Substitute.For<IReloj>());
        var reconstituido = (await repo.ObtenerPorDesembolsoAsync(programadoId, Ct))!;
        var fallido = reconstituido.Desembolsos.Single(d => d.Id == programadoId);
        fallido.Estado.Should().Be(EstadoDesembolso.Fallido);
        fallido.Falla!.Motivo.Valor.Should().Be("Cuenta bloqueada");
        fallido.Falla.Fecha.Should().Be(FechaEvento);
        reconstituido.PendientesDeResolver().Should().BeEmpty();
    }

    [Fact]
    public async Task RegistrarDevolucion_parcial_y_cancelacion_por_beca_Revocada_dejan_bitacora_y_outbox_con_contratos_Area_3()
    {
        var actor = UsuarioId.Nuevo();
        var (beca, becario, _, ids) = await SembrarCalendarioAsync(
            EstadoDeLaBeca.Revocada, 1200m, (300m, EstadoDesembolso.Pagado));
        var pagadoId = ids[0];

        await using var sp = CrearProveedor(actor);

        await using (var s1 = sp.CreateAsyncScope())
        {
            var r1 = await s1.ServiceProvider.GetRequiredService<ISender>().Send(
                new RegistrarDevolucion(pagadoId.Valor, FechaEvento, 100m, "USD", "Titular distinto", "DEV-300-100"), Ct);
            r1.EsExito.Should().BeTrue();
        }

        await using (var s2 = sp.CreateAsyncScope())
        {
            var r2 = await s2.ServiceProvider.GetRequiredService<ISender>().Send(
                new ReprogramarDesembolso(pagadoId.Valor, NuevaFecha: null), Ct);
            r2.EsExito.Should().BeTrue();
            r2.Valor.Cancelado.Should().BeTrue();
        }

        await using var lectura = _pg.CrearContexto();

        var bitacoraDev = await lectura.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == becario.Valor && b.Evento == nameof(DesembolsoDevuelto), Ct);
        var outboxDev = await lectura.Outbox.AsNoTracking().SingleAsync(o => o.Id == bitacoraDev.Id, Ct);
        using (var doc = JsonDocument.Parse(outboxDev.PayloadJson))
        {
            var r = doc.RootElement;
            r.GetProperty("becaId").GetGuid().Should().Be(beca.Valor);
            r.GetProperty("becarioId").GetGuid().Should().Be(becario.Valor);
            r.GetProperty("desembolsoId").GetGuid().Should().Be(pagadoId.Valor);
            r.GetProperty("montoDevuelto").GetDecimal().Should().Be(100m);
            r.GetProperty("moneda").GetString().Should().Be("USD");
            r.GetProperty("motivo").GetString().Should().Be("Titular distinto");
            r.GetProperty("referencia").GetString().Should().Be("DEV-300-100");
            r.GetProperty("accionEsperada").GetString().Should().Be(AccionesDeNotificacion.VerificarDatosDePago);
        }

        var bitacoraCanc = await lectura.Bitacora.AsNoTracking()
            .SingleAsync(b => b.BecarioId == becario.Valor && b.Evento == nameof(DesembolsoCancelado), Ct);
        var outboxCanc = await lectura.Outbox.AsNoTracking().SingleAsync(o => o.Id == bitacoraCanc.Id, Ct);
        using (var doc = JsonDocument.Parse(outboxCanc.PayloadJson))
        {
            var r = doc.RootElement;
            r.GetProperty("becaId").GetGuid().Should().Be(beca.Valor);
            r.GetProperty("becarioId").GetGuid().Should().Be(becario.Valor);
            r.GetProperty("desembolsoId").GetGuid().Should().Be(pagadoId.Valor);
            r.GetProperty("monto").GetDecimal().Should().Be(100m);
            r.GetProperty("moneda").GetString().Should().Be("USD");
            r.GetProperty("causa").GetString().Should().Be("Revocacion");
        }

        var repo = new CalendarioDesembolsosRepository(lectura, new RegistroDeAgregados(), Substitute.For<IReloj>());
        var reconstituido = (await repo.ObtenerPorDesembolsoAsync(pagadoId, Ct))!;
        var cancelado = reconstituido.Desembolsos.Single();
        cancelado.Estado.Should().Be(EstadoDesembolso.Cancelado);
        cancelado.Devolucion!.MontoDevuelto.Monto.Should().Be(100m);
        cancelado.CausaDeCancelacion.Should().Be(CausaDeCancelacion.Revocacion);
        cancelado.CanceladoEn.Should().Be(Ahora);
        reconstituido.Desembolsado().Monto.Should().Be(200m);
    }

    [Fact]
    public async Task Operaciones_rechazadas_no_dejan_filas_en_bitacora_ni_en_outbox()
    {
        var actor = UsuarioId.Nuevo();
        var (beca, becario, _, ids) = await SembrarCalendarioAsync(
            EstadoDeLaBeca.Activa, 1200m,
            (1000m, EstadoDesembolso.Pagado),
            (300m, EstadoDesembolso.Fallido));
        var pagadoId = ids[0];
        var fallidoId = ids[1];

        await using var sp = CrearProveedor(actor);

        await using (var s = sp.CreateAsyncScope())
        {
            var sender = s.ServiceProvider.GetRequiredService<ISender>();

            // 1. Falla sobre un Pagado -> rechazada.
            (await sender.Send(new RegistrarFallaDeDesembolso(pagadoId.Valor, FechaEvento, "Motivo"), Ct))
                .EsFallo.Should().BeTrue();

            // 2. Devolución sin motivo (FA-2) -> rechazada.
            (await sender.Send(new RegistrarDevolucion(pagadoId.Valor, FechaEvento, 100m, "USD", " ", "DEV-1"), Ct))
                .EsFallo.Should().BeTrue();

            // 3. Devolución mayor a lo pagado -> rechazada.
            (await sender.Send(new RegistrarDevolucion(pagadoId.Valor, FechaEvento, 1500m, "USD", "Error", "DEV-2"), Ct))
                .EsFallo.Should().BeTrue();

            // 4. Reprogramación que supera el tope (1000 + 300 > 1200) -> rechazada.
            (await sender.Send(new ReprogramarDesembolso(fallidoId.Valor, NuevaFecha), Ct))
                .Error.Codigo.Should().Be("Calendario.TopeExcedido");
        }

        await using var lectura = _pg.CrearContexto();
        (await lectura.Bitacora.AnyAsync(b => b.BecarioId == becario.Valor, Ct)).Should().BeFalse();
        var outbox = await lectura.Outbox.AsNoTracking().ToListAsync(Ct);
        outbox.Should().NotContain(o =>
            o.PayloadJson.Contains(beca.Valor.ToString()) || o.PayloadJson.Contains(becario.Valor.ToString()));
    }

    // ── Bandeja SQL y CA-44.6 en PostgreSQL ──────────────────────────────────

    [Fact]
    public async Task Consultas_SQL_de_bandeja_y_CA_44_6_muestran_solo_sin_resolver_y_descuentan_fallidos_y_devueltos()
    {
        var actor = UsuarioId.Nuevo();
        var (beca, _, programaId, ids) = await SembrarCalendarioAsync(
            EstadoDeLaBeca.Activa, 1200m,
            (300m, EstadoDesembolso.Programado),
            (300m, EstadoDesembolso.Pagado),
            (300m, EstadoDesembolso.Pagado));

        await using var sp = CrearProveedor(actor);
        await using (var s = sp.CreateAsyncScope())
        {
            var sender = s.ServiceProvider.GetRequiredService<ISender>();
            (await sender.Send(new RegistrarFallaDeDesembolso(ids[0].Valor, FechaEvento, "Sin fondos"), Ct))
                .EsExito.Should().BeTrue();
            (await sender.Send(new RegistrarDevolucion(ids[1].Valor, FechaEvento, 100m, "USD", "Parcial", "DEV-100"), Ct))
                .EsExito.Should().BeTrue();
            (await sender.Send(new RegistrarDevolucion(ids[2].Valor, FechaEvento, 300m, "USD", "Total", "DEV-300"), Ct))
                .EsExito.Should().BeTrue();
            (await sender.Send(new ReprogramarDesembolso(ids[2].Valor, NuevaFecha), Ct))
                .EsExito.Should().BeTrue();
        }

        await using (var sConsulta = sp.CreateAsyncScope())
        {
            var sender = sConsulta.ServiceProvider.GetRequiredService<ISender>();
            var bandeja = await sender.Send(new ObtenerDesembolsosPorResolver(programaId), Ct);
            bandeja.EsExito.Should().BeTrue();
            bandeja.Valor.Select(x => x.DesembolsoId).Should().BeEquivalentTo(new[] { ids[0].Valor, ids[1].Valor });
            bandeja.Valor.Single(x => x.DesembolsoId == ids[0].Valor).MontoPorResolver.Should().Be(300m);
            bandeja.Valor.Single(x => x.DesembolsoId == ids[1].Valor).MontoPorResolver.Should().Be(100m);

            // CA-44.6: 0 (fallido) + 200 (remanente parcial) + 0 (devuelto total) + 0 (nuevo programado) = 200 USD.
            var desembolsado = await sender.Send(new ObtenerMontoDesembolsado(programaId, beca.Valor), Ct);
            desembolsado.EsExito.Should().BeTrue();
            desembolsado.Valor.Should().Be(new MontoDesembolsadoDto(200m, "USD"));
        }
    }

    // ── Tarea 3.3: Manejador del outbox al Becario y multi-destino HTTP ──────

    private sealed class NotificadorCapturado : INotificadorDeIncidenciasAlBecario
    {
        public ConcurrentBag<AvisoDeIncidenciaDePago> Avisos { get; } = new();
        public bool Fallar { get; set; }

        public Task NotificarAsync(AvisoDeIncidenciaDePago aviso, CancellationToken ct = default)
        {
            if (Fallar)
                throw new HttpRequestException("Canal de notificación caído");
            Avisos.Add(aviso);
            return Task.CompletedTask;
        }
    }

    private sealed class ManejadorHttpCapturado : HttpMessageHandler
    {
        public ConcurrentBag<(string Url, string Cuerpo)> Recibidos { get; } = new();

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            var cuerpo = request.Content is null ? string.Empty : await request.Content.ReadAsStringAsync(ct);
            Recibidos.Add((request.RequestUri!.ToString(), cuerpo));
            return new HttpResponseMessage(HttpStatusCode.Accepted);
        }
    }

    [Fact]
    public async Task Despachador_del_outbox_notifica_al_Becario_motivo_y_accion_esperada_y_entrega_a_multiples_destinos_sin_revertir_ante_fallo()
    {
        var actor = UsuarioId.Nuevo();
        var (_, becario, _, ids) = await SembrarCalendarioAsync(
            EstadoDeLaBeca.Activa, 1200m,
            (300m, EstadoDesembolso.Programado),
            (300m, EstadoDesembolso.Pagado));

        var httpFalso = new ManejadorHttpCapturado();
        var destinos = new[]
        {
            new Uri("http://programas.test/internos/eventos"),
            new Uri("http://comunicaciones.test/internos/eventos")
        };
        var publicadorMulti = new PublicadorDeIntegracionHttp(new HttpClient(httpFalso), destinos);
        var notificador = new NotificadorCapturado();

        await using var sp = CrearProveedor(actor, notificador: notificador, publicador: publicadorMulti);

        await using (var s = sp.CreateAsyncScope())
        {
            var sender = s.ServiceProvider.GetRequiredService<ISender>();
            (await sender.Send(new RegistrarFallaDeDesembolso(ids[0].Valor, FechaEvento, "Cuenta bloqueada"), Ct))
                .EsExito.Should().BeTrue();
            (await sender.Send(new RegistrarDevolucion(ids[1].Valor, FechaEvento, 300m, "USD", "Cuenta inexistente", "DEV-AVISO"), Ct))
                .EsExito.Should().BeTrue();
        }

        await using var db = _pg.CrearContexto();
        var bitacoraIds = await db.Bitacora.AsNoTracking()
            .Where(b => b.BecarioId == becario.Valor)
            .Select(b => b.Id)
            .ToListAsync(Ct);
        var mensajes = await db.Outbox.AsNoTracking()
            .Where(o => bitacoraIds.Contains(o.Id))
            .OrderBy(o => o.CreadoEn)
            .ToListAsync(Ct);
        mensajes.Should().HaveCount(2);

        var despachador = sp.GetRequiredService<DespachadorDeOutbox>();

        // Si el manejador de notificación falla en el primer intento, el cambio de estado NO se revierte y se reintenta.
        notificador.Fallar = true;
        (await despachador.ProcesarAsync(mensajes[0].Id, Ct)).Should().BeFalse();

        await using (var dbVerif = _pg.CrearContexto())
        {
            (await dbVerif.Desembolsos.AsNoTracking().SingleAsync(d => d.DesembolsoId == ids[0].Valor, Ct))
                .Estado.Should().Be("Fallido");
            var pendiente = await dbVerif.Outbox.AsNoTracking().SingleAsync(o => o.Id == mensajes[0].Id, Ct);
            pendiente.ProcesadoEn.Should().BeNull();
            pendiente.Intentos.Should().Be(1);
        }

        // Al restablecerse, procesa ambos mensajes, notifica al Becario y entrega a Programas y Comunicaciones.
        notificador.Fallar = false;
        (await despachador.ProcesarAsync(mensajes[0].Id, Ct)).Should().BeTrue();
        (await despachador.ProcesarAsync(mensajes[1].Id, Ct)).Should().BeTrue();

        notificador.Avisos.Should().HaveCount(2);
        notificador.Avisos.Should().Contain(a =>
            a.BecarioId == becario.Valor
            && a.TipoEvento == nameof(DesembolsoFallido)
            && a.Motivo == "Cuenta bloqueada"
            && a.AccionEsperada == AccionesDeNotificacion.VerificarDatosDePago);
        notificador.Avisos.Should().Contain(a =>
            a.BecarioId == becario.Valor
            && a.TipoEvento == nameof(DesembolsoDevuelto)
            && a.Motivo == "Cuenta inexistente"
            && a.AccionEsperada == AccionesDeNotificacion.VerificarDatosDePago);

        httpFalso.Recibidos.Count(x => x.Url == "http://programas.test/internos/eventos").Should().BeGreaterThanOrEqualTo(2);
        httpFalso.Recibidos.Count(x => x.Url == "http://comunicaciones.test/internos/eventos").Should().BeGreaterThanOrEqualTo(2);
    }
}

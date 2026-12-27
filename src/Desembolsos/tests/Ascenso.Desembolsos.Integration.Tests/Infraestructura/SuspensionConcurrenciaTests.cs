using NSubstitute;
using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Application.Calendario;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Infrastructure.Persistencia;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;

namespace Ascenso.Desembolsos.Integration.Tests.Infraestructura;

public partial class ConfirmacionPersistenciaYConcurrenciaTests
{
    private static AplicarSuspensionDeBeca Suspender(BecaId id) => new(Guid.NewGuid(), id, 3, 2,
        Ahora.AddMinutes(-1).ToOffset(TimeSpan.FromHours(-4)),
        new(Guid.NewGuid(), "PorIncumplimientoORevision", "Motivo", "Informe", null, true));

    private static Result<ResultadoDeConfirmacion> Pagar(CalendarioDeDesembolsos cal, DesembolsoId id)
    {
        var actor = UsuarioId.Nuevo();
        var pago = DatosDelPago.Crear(FechaPago, Dinero.Crear(300, "USD").Valor, "Transferencia", "C1",
            Destinatario.ParaBecario(cal.BecarioId)).Valor.ConCuentaDestino("**** 4321");
        var huella = HuellaDeConfirmacionDePago.Calcular(id, pago, false);
        return cal.ConfirmarPago(id, pago, new EstadoBecaParaPagos(cal.BecaId, EstadoDeBecaParaCalendario.Activa),
            new ComprobanteOtp(OperacionesSensibles.ConfirmarDesembolso, actor.Valor, huella, Ahora), false, actor, Ahora);
    }

    [Fact]
    public async Task SuspensionConcurrencia_AlReactivarConConflicto_RevierteBitacoraYReintentaUnaVez()
    {
        var (id, becario, programa, cal, _) = await SembrarCalendarioProgramadoAsync();
        var (db, repo) = CrearRepositorio();
        await using var limpieza = db;
        var previo = CalendarioDeDesembolsos.Reconstituir(CalendarioId.Nuevo(), id, becario,
            PeriodoAcademico.Crear("2025-2").Valor, ModalidadDePago.Mensual, cal.MontoAprobadoDelPeriodo,
            [Desembolso.Programar(Dinero.Crear(300, "USD").Valor, FechaPago, Destinatario.ParaBecario(becario))]);
        await repo.AgregarAsync(previo, Ct);
        await db.SaveChangesAsync();
        await db.BecasParaPagos.Where(b => b.BecaId == id.Valor)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.VersionDeEstado, 2L).SetProperty(b => b.VersionFinanciera, 2L));
        var periodo = Guid.NewGuid();
        var consulta = Substitute.For<IConsultaDePeriodo>();
        consulta.CoincideAsync(periodo, cal.Periodo, Arg.Any<DateOnly>(), Arg.Any<CancellationToken>()).Returns(true);
        await using var proveedor = CrearProveedor(UsuarioId.Nuevo, periodos: consulta);
        async Task<Result> Aplicar(IComando cmd)
        {
            await using var intento = proveedor.CreateAsyncScope();
            return await intento.ServiceProvider.GetRequiredService<ISender>().Send(cmd, Ct);
        }
        var e = new AplicarReactivacionDeBeca(Guid.NewGuid(), id.Valor, becario.Valor, Guid.NewGuid(), programa,
            "2026-1", periodo, 5, 3, Ahora);
        (await Aplicar(e)).EsFallo.Should().BeTrue();
        (await Aplicar(Suspender(id))).EsExito.Should().BeTrue();
        var antes = await db.Outbox.CountAsync();
        await db.Database.ExecuteSqlRawAsync(
            "ALTER TABLE desembolsos.bitacora ADD CONSTRAINT prueba_hu47 CHECK (evento <> 'DesembolsoReanudado') NOT VALID");
        try
        {
            Func<Task> fallo = () => Aplicar(e);
            await fallo.Should().ThrowAsync<DbUpdateException>();
            (await db.Outbox.CountAsync()).Should().Be(antes);
            (await db.EventosProcesados.AnyAsync(x => x.EventoId == e.EventoId)).Should().BeFalse();
            (await db.BecasParaPagos.AsNoTracking().SingleAsync(x => x.BecaId == id.Valor)).Estado.Should().Be("Suspendida");
        }
        finally { await db.Database.ExecuteSqlRawAsync("ALTER TABLE desembolsos.bitacora DROP CONSTRAINT prueba_hu47"); }
        (await Aplicar(e)).EsExito.Should().BeTrue();
        (await Aplicar(e)).EsExito.Should().BeTrue();
        (await db.Outbox.CountAsync()).Should().Be(antes + 3);
        var estados = await (from pago in db.Desembolsos join c in db.Calendarios on pago.CalendarioId equals c.CalendarioId
            where c.BecaId == id.Valor select pago.Estado).ToListAsync();
        estados.Should().BeEquivalentTo("Cancelado", "Programado");
        (await db.Outbox.AnyAsync(x => x.TipoEvento == "DesembolsosReanudadosPorReactivacion")).Should().BeTrue();
        (await db.Outbox.AnyAsync(x => x.TipoEvento == "DesembolsoCancelado")).Should().BeTrue();
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Fallo_tardio_revierte_todos_los_efectos_y_conserva_el_pendiente(bool fallaBitacora)
    {
        var (id, becario, _, cal, pagado) = await SembrarCalendarioProgramadoAsync();
        var pendiente = Suspender(id);
        await using var proveedor = CrearProveedor(UsuarioId.Nuevo);
        async Task Aplicar()
        {
            await using var intento = proveedor.CreateAsyncScope();
            (await intento.ServiceProvider.GetRequiredService<ISender>().Send(pendiente, Ct)).EsExito.Should().BeTrue();
        }
        await Aplicar(); // La réplica sembrada aún carece de cursor.
        var (escritura, repo) = CrearRepositorio();
        await using var limpieza = escritura;
        await using (var tx = await escritura.Database.BeginTransactionAsync())
        {
            var primero = (await repo.ObtenerPorDesembolsoConBloqueoAsync(pagado, Ct))!;
            Pagar(primero, pagado).EsExito.Should().BeTrue();
            await repo.ActualizarAsync(primero, Ct);
            var segundo = CalendarioDeDesembolsos.Reconstituir(CalendarioId.Nuevo(), id, becario,
                PeriodoAcademico.Crear("2026-2").Valor, ModalidadDePago.Mensual, cal.MontoAprobadoDelPeriodo,
                [Desembolso.Programar(Dinero.Crear(300, "USD").Valor, FechaPago, Destinatario.ParaBecario(becario))]);
            await repo.AgregarAsync(segundo, Ct);
            await escritura.SaveChangesAsync();
            await escritura.BecasParaPagos.Where(b => b.BecaId == id.Valor)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.VersionDeEstado, 2L).SetProperty(b => b.VersionFinanciera, 2L));
            await tx.CommitAsync();
        }
        var outboxAntes = await escritura.Outbox.CountAsync();
        var bitacoraAntes = await escritura.Bitacora.CountAsync();
        await escritura.Database.ExecuteSqlRawAsync(fallaBitacora
            ? "ALTER TABLE desembolsos.bitacora ADD CONSTRAINT prueba_fallo_hu45 CHECK (evento <> 'DesembolsoDetenido') NOT VALID"
            : "ALTER TABLE desembolsos.outbox ADD CONSTRAINT prueba_fallo_hu45 CHECK (tipo_evento <> 'DesembolsosDetenidosPorSuspension') NOT VALID");
        try
        {
            Func<Task> fallar = Aplicar;
            await fallar.Should().ThrowAsync<DbUpdateException>();
            await using var db = _pg.CrearContexto();
            var replica = await db.BecasParaPagos.SingleAsync(b => b.BecaId == id.Valor);
            replica.Estado.Should().Be("Activa");
            replica.VersionFinanciera.Should().Be(2);
            replica.Suspension.Should().BeNull();
            (await db.EventosProcesados.AnyAsync(e => e.EventoId == pendiente.EventoId)).Should().BeFalse();
            (await db.Set<SuspensionPendienteFila>().AnyAsync(e => e.EventoId == pendiente.EventoId)).Should().BeTrue();
            (await db.ConciliacionesDePago.AnyAsync(c => c.BecaId == id.Valor)).Should().BeFalse();
            (await db.Outbox.CountAsync()).Should().Be(outboxAntes);
            (await db.Bitacora.CountAsync()).Should().Be(bitacoraAntes);
            (await (from d in db.Desembolsos join c in db.Calendarios on d.CalendarioId equals c.CalendarioId
                where c.BecaId == id.Valor select d.Estado).ToListAsync()).Should().BeEquivalentTo("Programado", "Pagado");
        }
        finally
        {
            await escritura.Database.ExecuteSqlRawAsync(fallaBitacora
                ? "ALTER TABLE desembolsos.bitacora DROP CONSTRAINT prueba_fallo_hu45"
                : "ALTER TABLE desembolsos.outbox DROP CONSTRAINT prueba_fallo_hu45");
        }
        await Aplicar();
        await Aplicar();
        (await escritura.Outbox.CountAsync()).Should().Be(outboxAntes + 3);
        (await escritura.Bitacora.CountAsync()).Should().Be(bitacoraAntes + 2);
        (await escritura.ConciliacionesDePago.CountAsync(c => c.BecaId == id.Valor)).Should().Be(1);
        (await escritura.EventosProcesados.CountAsync(e => e.EventoId == pendiente.EventoId)).Should().Be(1);
        (await escritura.Set<SuspensionPendienteFila>().AnyAsync(e => e.EventoId == pendiente.EventoId)).Should().BeFalse();
    }

    private async Task EsperarBloqueo(int pid)
    {
        using var limite = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        await using var observador = new NpgsqlConnection(_pg.CadenaDeConexion);
        await observador.OpenAsync(limite.Token);
        await using var consulta = new NpgsqlCommand("SELECT cardinality(pg_blocking_pids($1)) > 0", observador);
        consulta.Parameters.Add(new NpgsqlParameter<int> { TypedValue = pid });
        while (!(bool)(await consulta.ExecuteScalarAsync(limite.Token))!)
            await Task.Delay(10, limite.Token);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(false, true)]
    public async Task Pago_y_cambio_de_estado_releen_tras_el_bloqueo(bool pagoPrimero, bool revocar)
    {
        var (id, becario, programa, _, desembolso) = await SembrarCalendarioProgramadoAsync();
        await using var proveedor = CrearProveedor(UsuarioId.Nuevo);
        await using var scope = proveedor.CreateAsyncScope();
        var servicios = scope.ServiceProvider;
        var db = servicios.GetRequiredService<DesembolsosDbContext>();
        await db.BecasParaPagos.Where(b => b.BecaId == id.Valor)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.VersionFinanciera, 2L).SetProperty(b => b.VersionDeEstado, 2L));
        var uow = servicios.GetRequiredService<IUnidadDeTrabajo>();
        await uow.IniciarTransaccionAsync(Ct);
        Task<Result> Procesar() => revocar
            ? servicios.GetRequiredService<IRequestHandler<AplicarRevocacionDeBeca, Result>>()
                .Handle(new(new(Guid.NewGuid(), id.Valor, becario.Valor, programa, 3, 2, Ahora.AddSeconds(-2))), Ct)
            : servicios.GetRequiredService<IRequestHandler<AplicarSuspensionDeBeca, Result>>().Handle(Suspender(id), Ct);
        var (dbPago, pagos) = CrearRepositorio();
        await using var disposePago = dbPago;
        await using var txPago = await dbPago.Database.BeginTransactionAsync();
        if (pagoPrimero)
        {
            var cal = (await pagos.ObtenerPorDesembolsoConBloqueoAsync(desembolso, Ct))!;
            Pagar(cal, desembolso).EsExito.Should().BeTrue();
            await pagos.ActualizarAsync(cal, Ct);
            await dbPago.SaveChangesAsync();
            var esperando = Procesar();
            await EsperarBloqueo(((NpgsqlConnection)db.Database.GetDbConnection()).ProcessID);
            await txPago.CommitAsync();
            (await esperando).EsExito.Should().BeTrue();
            await uow.ConfirmarAsync(Ct);
        }
        else
        {
            (await Procesar()).EsExito.Should().BeTrue();
            var esperando = pagos.ObtenerPorDesembolsoConBloqueoAsync(desembolso, Ct);
            await EsperarBloqueo(((NpgsqlConnection)dbPago.Database.GetDbConnection()).ProcessID);
            await uow.ConfirmarAsync(Ct);
            Pagar((await esperando)!, desembolso).EsFallo.Should().BeTrue();
            await txPago.RollbackAsync();
        }
        await using var lectura = _pg.CrearContexto();
        (await lectura.Desembolsos.SingleAsync(d => d.DesembolsoId == desembolso.Valor)).Estado.Should()
            .Be(pagoPrimero ? "Pagado" : revocar ? "Cancelado" : "Detenido");
        (await lectura.ConciliacionesDePago.CountAsync(c => c.BecaId == id.Valor)).Should().Be(pagoPrimero ? 1 : 0);
    }

    [Fact]
    public async Task Crear_calendario_espera_la_suspension_y_relee_la_replica()
    {
        var (id, _, _, calendario, _) = await SembrarCalendarioProgramadoAsync();
        await using var proveedor = CrearProveedor(UsuarioId.Nuevo);
        await using var primero = proveedor.CreateAsyncScope();
        await using var segundo = proveedor.CreateAsyncScope();
        var db = primero.ServiceProvider.GetRequiredService<DesembolsosDbContext>();
        await db.Desembolsos.Where(x => x.CalendarioId == calendario.Id.Valor).ExecuteDeleteAsync();
        await db.Calendarios.Where(x => x.BecaId == id.Valor).ExecuteDeleteAsync();
        await db.BecasParaPagos.Where(x => x.BecaId == id.Valor)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.VersionFinanciera, 2L).SetProperty(b => b.VersionDeEstado, 2L));
        var uow = primero.ServiceProvider.GetRequiredService<IUnidadDeTrabajo>();
        await uow.IniciarTransaccionAsync(Ct);
        (await primero.ServiceProvider.GetRequiredService<IRequestHandler<AplicarSuspensionDeBeca, Result>>()
            .Handle(Suspender(id), Ct)).EsExito.Should().BeTrue();
        var db2 = segundo.ServiceProvider.GetRequiredService<DesembolsosDbContext>();
        await db2.Database.OpenConnectionAsync();
        var pid = ((NpgsqlConnection)db2.Database.GetDbConnection()).ProcessID;
        var intento = segundo.ServiceProvider.GetRequiredService<ISender>().Send(new ProgramarCalendario(id.Valor,
            ModalidadDePago.Mensual, [new(300, new DateOnly(2026, 3, 1), TipoDeDestinatario.Becario)]));
        await EsperarBloqueo(pid);
        await uow.ConfirmarAsync(Ct);
        (await intento).EsFallo.Should().BeTrue();
        (await db2.Calendarios.AnyAsync(c => c.BecaId == id.Valor)).Should().BeFalse();
    }
}

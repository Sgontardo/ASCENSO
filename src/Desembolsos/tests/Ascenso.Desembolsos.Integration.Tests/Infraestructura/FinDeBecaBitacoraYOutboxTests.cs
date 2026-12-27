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
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FinDeBeca_AnteFalloDePersistencia_RevierteTodoYReintentaUnaVez(bool fallaBitacora)
    {
        var (id, becario, programa, cal, pagado) = await SembrarCalendarioProgramadoAsync();
        var datos = new FinDeBeca(Guid.NewGuid(), id.Valor, becario.Valor, programa, 3, 2, Ahora.AddSeconds(-2));
        IComando cmd = fallaBitacora ? new AplicarRevocacionDeBeca(datos) : new AplicarConclusionDeBeca(datos);
        await using var proveedor = CrearProveedor(UsuarioId.Nuevo);
        async Task Aplicar()
        {
            await using var intento = proveedor.CreateAsyncScope();
            (await intento.ServiceProvider.GetRequiredService<ISender>().Send(cmd, Ct)).EsExito.Should().BeTrue();
        }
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
            ? "ALTER TABLE desembolsos.bitacora ADD CONSTRAINT prueba_fallo_hu48 CHECK (evento <> 'DesembolsoCancelado') NOT VALID"
            : "ALTER TABLE desembolsos.outbox ADD CONSTRAINT prueba_fallo_hu48 CHECK (tipo_evento <> 'DesembolsosCanceladosPorFinDeBeca') NOT VALID");
        try
        {
            Func<Task> fallar = Aplicar;
            await fallar.Should().ThrowAsync<DbUpdateException>();
            await using var db = _pg.CrearContexto();
            var replica = await db.BecasParaPagos.SingleAsync(b => b.BecaId == id.Valor);
            replica.Estado.Should().Be("Activa");
            replica.VersionFinanciera.Should().Be(2);
            replica.Suspension.Should().BeNull();
            (await db.EventosProcesados.AnyAsync(e => e.EventoId == datos.EventoId)).Should().BeFalse();
            (await db.ConciliacionesDePago.AnyAsync(c => c.BecaId == id.Valor)).Should().BeFalse();
            (await db.Outbox.CountAsync()).Should().Be(outboxAntes);
            (await db.Bitacora.CountAsync()).Should().Be(bitacoraAntes);
            (await (from d in db.Desembolsos join c in db.Calendarios on d.CalendarioId equals c.CalendarioId
                where c.BecaId == id.Valor select d.Estado).ToListAsync()).Should().BeEquivalentTo("Programado", "Pagado");
        }
        finally
        {
            await escritura.Database.ExecuteSqlRawAsync(fallaBitacora
                ? "ALTER TABLE desembolsos.bitacora DROP CONSTRAINT prueba_fallo_hu48"
                : "ALTER TABLE desembolsos.outbox DROP CONSTRAINT prueba_fallo_hu48");
        }
        await Task.WhenAll(Aplicar(), Aplicar());
        (await escritura.Outbox.CountAsync()).Should().Be(outboxAntes + 3);
        (await escritura.Bitacora.CountAsync()).Should().Be(bitacoraAntes + 2);
        (await escritura.ConciliacionesDePago.CountAsync(c => c.BecaId == id.Valor)).Should().Be(1);
        (await escritura.BecasParaPagos.AsNoTracking().SingleAsync(b => b.BecaId == id.Valor))
            .Estado.Should().Be(fallaBitacora ? "Revocada" : "Concluida");
        var estados = await (from d in escritura.Desembolsos join c in escritura.Calendarios on d.CalendarioId equals c.CalendarioId
            where c.BecaId == id.Valor select d.Estado).ToListAsync();
        estados.Should().BeEquivalentTo("Pagado", "Cancelado");
        var mensajes = (await escritura.Outbox.ToListAsync()).Where(x => x.PayloadJson.Contains(id.Valor.ToString()))
            .Select(x => x.TipoEvento).ToList();
        mensajes.Should().Contain(["DesembolsoCancelado", "DesembolsosCanceladosPorFinDeBeca", "PagoPosteriorAlCambioDeEstado"]);
    }
}

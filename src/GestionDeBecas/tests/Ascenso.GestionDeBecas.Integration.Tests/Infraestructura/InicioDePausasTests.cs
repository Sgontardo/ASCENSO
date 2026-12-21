using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using NSubstitute;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]
public class InicioDePausasTests(PostgresFixture postgres)
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Reanudacion_y_doble_ejecucion_conservan_un_resultado(bool otraSuspension)
    {
        var reloj = Substitute.For<IReloj>();
        var ahora = new DateTimeOffset(2027, 5, 2, 3, 30, 0, TimeSpan.Zero);
        reloj.Ahora.Returns(_ => ahora);
        var zona = TimeZoneInfo.CreateCustomTimeZone("Fundación", TimeSpan.FromHours(-4), "Local", "Local");
        await using var bd = await postgres.CrearBaseMigradaAsync(s =>
        {
            s.AddSingleton(reloj);
            s.AddSingleton(zona);
        });
        var id = Guid.NewGuid();
        var solicitud = Guid.NewGuid();
        var inicio = new DateOnly(2027,5,2);
        var actor = Guid.NewGuid();
        await using (var scope = bd.CrearScope())
        {
            var sp = scope.ServiceProvider;
            var alta = await sp.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(Guid.NewGuid(), id,
                Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), null, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(),
                "2026-1", 1200m, "USD", 4, false));
            Assert.True(alta.EsExito);
            var db = sp.GetRequiredService<GestionDeBecasDbContext>();
            db.Add(new SolicitudDePausa(solicitud, id, Guid.NewGuid(), "privado", inicio, inicio.AddDays(1),
                "becas/privado.pdf", 30, actor, false, Guid.NewGuid(), ahora, EstadoSolicitudDePausa.Aprobada,
                DecididaPor: actor, DecididaEn: ahora));
            await db.SaveChangesAsync();
            if (otraSuspension)
            {
                var repo = sp.GetRequiredService<IBecaRepository>();
                var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
                await unidad.IniciarTransaccionAsync();
                var b = (await repo.ObtenerPorIdConBloqueoAsync(new BecaId(id)))!;
                var decision = ContextoDeDecision.Crear(actor, "Coordinador", ahora, "Revisión").Valor;
                Assert.True(b.Suspender(TipoDeSuspension.PorIncumplimientoORevision, "Revisión", "Resolver", null, true, decision).EsExito);
                await repo.GuardarAsync(b);
                await unidad.ConfirmarAsync();
            }
        }
        async Task Ejecutar()
        {
            await using var scope = bd.CrearScope();
            await scope.ServiceProvider.GetRequiredService<ProcesoDeInicioDePausas>().Ejecutar(default);
        }
        await Ejecutar();
        await using var consulta = bd.CrearScope();
        var servicios = consulta.ServiceProvider;
        var contexto = servicios.GetRequiredService<GestionDeBecasDbContext>();
        Assert.False(await contexto.EventosProcesados.AnyAsync(x => x.EventoId == solicitud));
        ahora = ahora.AddDays(1);
        await Task.WhenAll(Ejecutar(), Ejecutar());
        ahora = ahora.AddDays(2);
        await Ejecutar();
        var p = await contexto.Set<SolicitudDePausa>().AsNoTracking().SingleAsync();
        Assert.Equal(EstadoSolicitudDePausa.Aprobada, p.Estado);
        Assert.Equal(otraSuspension, p.NoAplicableEn.HasValue);
        Assert.Equal(!otraSuspension, p.AplicadaEn.HasValue);
        Assert.Equal(1, await contexto.EventosProcesados.CountAsync(x => x.EventoId == solicitud));
        Assert.Equal(1, await contexto.OutboxMensajes.CountAsync(x => x.Tipo == "BecaSuspendida"));
        Assert.Equal(otraSuspension ? 1 : 0, await contexto.OutboxMensajes.CountAsync(x => x.Tipo == "PausaNoAplicada"));
        if (otraSuspension) return;
        var repositorio = servicios.GetRequiredService<IBecaRepository>();
        var u = servicios.GetRequiredService<IUnidadDeTrabajo>();
        await u.IniciarTransaccionAsync();
        var beca = (await repositorio.ObtenerPorIdConBloqueoAsync(new BecaId(id)))!;
        var evidencia = VerificacionDeMatricula.Crear(id, beca.PeriodoAcademicoId, beca.PeriodoActual, true).Valor;
        Assert.True(beca.Reactivar(evidencia, ContextoDeDecision.Crear(actor, "Coordinador", ahora, "Regreso").Valor).EsExito);
        await repositorio.GuardarAsync(beca);
        await u.ConfirmarAsync();
        Assert.Single(await servicios.GetRequiredService<IAlertasDeReporte>().Historicas(id, default));
    }
}

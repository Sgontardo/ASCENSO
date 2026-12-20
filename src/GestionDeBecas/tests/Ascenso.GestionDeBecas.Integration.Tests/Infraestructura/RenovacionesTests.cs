using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Otorgamiento;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using Ascenso.GestionDeBecas.Infrastructure.Mensajeria;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]
public class RenovacionesTests(PostgresFixture postgres)
{
    sealed class Receptor : HttpMessageHandler
    {
        public int Intentos;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
            => Task.FromResult(new HttpResponseMessage(++Intentos == 1 ? System.Net.HttpStatusCode.ServiceUnavailable : System.Net.HttpStatusCode.OK));
    }

    [Fact]
    public async Task Renovacion_reintenta_el_aviso_sin_repetir_la_solicitud()
    {
        var receptor = new Receptor();
        await using var baseDatos = await postgres.CrearBaseMigradaAsync(s =>
            s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => receptor),
            new Dictionary<string, string?> { ["GESTION_BECAS_COMUNICACIONES_EVENTOS_URL"] = "https://comunicaciones/internos/eventos" });
        var id = Guid.NewGuid();
        var persona = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var renovacionId = Guid.NewGuid();
        var periodoId = Guid.NewGuid();
        var ahora = DateTimeOffset.UtcNow;
        var decision = ContextoDeDecision.Crear(persona, "Becario", ahora, "Solicitar renovación").Valor;
        var ventana = new VentanaDeRenovacion(new ProgramaId(programa), periodoId,
            PeriodoAcademico.Crear("2026-2").Valor, ahora.AddDays(-1), ahora.AddDays(1));

        await using (var scope = baseDatos.CrearScope())
        {
            var servicios = scope.ServiceProvider;
            var otorgamiento = await servicios.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(
                Guid.NewGuid(), id, Guid.NewGuid(), Guid.NewGuid(), persona, null, programa, Guid.NewGuid(),
                Guid.NewGuid(), "2026-1", 1200m, "USD", 4, false));
            otorgamiento.EsExito.Should().BeTrue();
            var repositorio = servicios.GetRequiredService<IBecaRepository>();
            var unidad = servicios.GetRequiredService<IUnidadDeTrabajo>();
            await unidad.IniciarTransaccionAsync();
            var beca = (await repositorio.ObtenerPorIdConBloqueoAsync(new BecaId(id)))!;
            beca.SolicitarRenovacion(renovacionId, ventana, Dinero.Crear(900, "USD").Valor, decision)
                .EsExito.Should().BeTrue();
            await repositorio.GuardarAsync(beca);
            await unidad.ConfirmarAsync();
        }
        await using var lectura = baseDatos.CrearScope();
        var db = lectura.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var despacho = lectura.ServiceProvider.GetRequiredService<DespachadorDeOutbox>();
        (await despacho.DespacharPendientesAsync()).Should().Be(0);
        (await db.Renovaciones.SingleAsync()).Id.Should().Be(renovacionId);
        (await despacho.DespacharPendientesAsync()).Should().Be(1);
        receptor.Intentos.Should().Be(2);
        (await db.Bitacora.CountAsync(b => b.TipoDeEvento == "RenovacionSolicitada")).Should().Be(1);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task La_decision_sobrevive_al_fallo_de_comunicaciones(bool aprobar)
    {
        var receptor = new Receptor();
        await using var baseDatos = await postgres.CrearBaseMigradaAsync(s =>
            s.AddHttpClient("OutboxEventos").ConfigurePrimaryHttpMessageHandler(() => receptor),
            new Dictionary<string, string?> { ["GESTION_BECAS_COMUNICACIONES_EVENTOS_URL"] = "https://comunicaciones/internos/eventos" });
        var ahora = DateTimeOffset.UtcNow;
        var persona = Guid.NewGuid();
        var id = Guid.NewGuid();
        var programa = Guid.NewGuid();
        var periodo = Guid.NewGuid();
        await using var scope = baseDatos.CrearScope();
        var sp = scope.ServiceProvider;
        await sp.GetRequiredService<ISender>().Send(new ProcesarOfertaAceptada(
            Guid.NewGuid(),id,Guid.NewGuid(),Guid.NewGuid(),persona,null,programa,Guid.NewGuid(),
            periodo,"2026-1",1200m,"USD",4,false));
        var repo = sp.GetRequiredService<IBecaRepository>();
        var unidad = sp.GetRequiredService<IUnidadDeTrabajo>();
        var db = sp.GetRequiredService<GestionDeBecasDbContext>();
        var actor = Guid.NewGuid();
        var c = ContextoDeDecision.Crear(actor,"Coordinador",ahora,"Evaluar renovación").Valor;
        var ventana = new VentanaDeRenovacion(new(programa),Guid.NewGuid(),PeriodoAcademico.Crear("2026-2").Valor,
            ahora.AddDays(-1),ahora.AddDays(1));
        await unidad.IniciarTransaccionAsync();
        var b = (await repo.ObtenerPorIdConBloqueoAsync(new(id)))!;
        var r = b.SolicitarRenovacion(Guid.NewGuid(),ventana,Dinero.Crear(675,"USD").Valor,c).Valor;
        b.RegistrarResultadoDeReserva(r.Id,Guid.NewGuid(),c);
        await repo.GuardarAsync(b);
        await unidad.ConfirmarAsync();
        await db.OutboxMensajes.ExecuteUpdateAsync(u => u.SetProperty(x => x.ProcesadoEn,ahora));
        var lectura = sp.GetRequiredService<ILecturaRenovaciones>();
        var respaldo = new ContextoDeRenovacion(ventana,r.Monto,15,new(b.Id,periodo,true,18,false),actor,false);
        var seguimiento = Guid.NewGuid();
        db.Add(new SeguimientoFila { Id = seguimiento, BecaId = id, PeriodoAcademicoId = periodo, Periodo = "2026-1", Limite = new(2026,12,1) });
        var reporte = new ReporteAcademico(Guid.NewGuid(),1,"Recibido",new(16,6,0,"Vigente",new()),new(),false,ahora,null,0,20);
        db.Add(new ReporteFila { Id = reporte.Id, SeguimientoId = seguimiento, Version = 1, EsVigente = true,
            Datos = System.Text.Json.JsonSerializer.Serialize(reporte) });
        await db.SaveChangesAsync();
        Assert.Null(await lectura.Evaluar(b,respaldo,default));
        var ev = Guid.NewGuid();
        db.Add(new EvaluacionFila(ev,seguimiento,reporte.Id,"Cumple","[]",null,ahora,false));
        db.Add(new ConsecuenciaPropuesta(Guid.NewGuid(),seguimiento,"Evaluacion",ev,ConsecuenciaDePermanencia.Suspension,"Pendiente")
            { PropuestaEn = ahora });
        await db.SaveChangesAsync();
        var vigente = (await lectura.Evaluar(b,respaldo,default))!;
        Assert.Equal(16,vigente.Promedio);
        Assert.True(vigente.HayConsecuenciaPendiente);
        await db.Set<ConsecuenciaPropuesta>().ExecuteUpdateAsync(u => u.SetProperty(x => x.Estado,"Descartada"));
        await unidad.IniciarTransaccionAsync();
        b = (await repo.ObtenerPorIdConBloqueoAsync(new(id)))!;
        r = b.BuscarRenovacion(r.Id)!;
        var d = DictamenDeRenovacion.Evaluar(b,r,await lectura.Evaluar(b,respaldo,default),15);
        Assert.Equal(MotivoDeDictamen.Aprobable,d.Motivo);
        Assert.True((aprobar ? b.AprobarRenovacion(r,d,c) : b.RechazarRenovacion(r,"Motivo",c,d)).EsExito);
        await repo.GuardarAsync(b);
        await unidad.ConfirmarAsync();
        var despacho = sp.GetRequiredService<DespachadorDeOutbox>();
        Assert.Equal(0,await despacho.DespacharPendientesAsync());
        Assert.Equal(1,await despacho.DespacharPendientesAsync());
        Assert.Equal(2,receptor.Intentos);
        var guardada = (await repo.ObtenerPorIdAsync(new(id)))!.BuscarRenovacion(r.Id)!;
        Assert.Equal(aprobar ? EstadoDeRenovacion.Aprobada : EstadoDeRenovacion.Rechazada,guardada.Estado);
        Assert.Equal(ev,guardada.Decision!.Evaluacion!.EvaluacionId);
        var tipo = aprobar ? "RenovacionAprobada" : "RenovacionRechazada";
        Assert.Single(await db.Bitacora.Where(x => x.TipoDeEvento == tipo && x.ActorId == actor).ToListAsync());
    }
}

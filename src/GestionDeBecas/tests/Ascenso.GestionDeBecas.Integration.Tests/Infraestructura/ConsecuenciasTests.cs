using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Seguimiento;
using Ascenso.GestionDeBecas.Infrastructure.Persistencia;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using C = Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas.ConsecuenciaDePermanencia;
namespace Ascenso.GestionDeBecas.Integration.Tests.Infraestructura;

[Collection(ColeccionPostgres.Nombre)]
public class ConsecuenciasTests(PostgresFixture postgres)
{
    public static async Task<Guid> Preparar(GestionDeBecasDbContext db, string estado = "Activa", C original = C.Suspension)
    {
        var id = Guid.NewGuid();
        db.Add(new BecaFila
        {
            Id = id,
            OfertaId = id,
            PersonaId = id,
            ProgramaId = id,
            UniversidadId = id,
            BecarioId = id,
            PeriodoAcademicoId = id,
            PeriodoActual = "2026-2",
            MontoAprobadoDelPeriodo = 600,
            DuracionEnPeriodos = 2,
            Estado = estado,
            VersionDeEstado = 2,
            VersionFinanciera = 2,
            PeriodosCubiertos = 1
        });
        if (estado == "Suspendida")
        {
            var beca = db.Becas.Local.Single();
            beca.SuspensionId = Guid.NewGuid();
            beca.ActorSuspension = id;
            beca.SuspendidaEn = DateTimeOffset.UtcNow.AddDays(-1);
            beca.MotivoSuspension = "Pendiente";
            beca.AccionEsperada = "Entregar reporte";
            beca.TipoSuspension = "PorIncumplimientoORevision";
        }
        db.Add(new SeguimientoFila { Id = id, BecaId = id, PeriodoAcademicoId = id, Periodo = "2026-2", Limite = new(2026, 10, 1) });
        db.Add(new ConsecuenciaPropuesta(id, id, "ReporteNoEntregado", id, original, "Pendiente") { PropuestaEn = DateTimeOffset.UtcNow });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        return id;
    }

    [Fact]
    public async Task Bandeja_incluye_reporte_evaluado_y_condiciones()
    {
        await using var bd = await postgres.CrearBaseMigradaAsync();
        await using var scope = bd.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var id = await Preparar(db);
        var ahora = DateTimeOffset.UtcNow;
        var datos = new DatosAcademicos(13, 2, 0, "Inscrito", new());
        var s = new SeguimientoAcademico(id, id, id, "2026-2", default, [new(id, 1, "Recibido", datos, new(), false, ahora, null, 0, 20)]);
        s.Evaluar(new(0, 20, [new("Nota", 1, true, true, 15, Consecuencia: C.Suspension)], id), id, id, id, ahora);
        db.Add(new ReporteFila { Id = id, SeguimientoId = id, Version = 1, EsVigente = true, Datos = System.Text.Json.JsonSerializer.Serialize(s.Vigente) });
        new EvaluacionesDePermanencia(db).Guardar(s);
        await db.SaveChangesAsync();
        var consultas = scope.ServiceProvider.GetRequiredService<IIncumplimientos>();
        var referencia = (await consultas.Pendientes(default)).Single(x => x.Propuesta.Origen == "Evaluacion");
        var detalle = (await consultas.Detalle(referencia, default))!;
        Assert.Equal(id, detalle.Reporte!.Id);
        var nota = Assert.Single(detalle.Incumplidas);
        Assert.Contains("15", nota.Esperado);
        Assert.Contains("13", nota.Obtenido);
    }

    [Fact]
    public async Task Serializa_sin_crear_reporte()
    {
        await using var bd = await postgres.CrearBaseMigradaAsync();
        await using var scope = bd.CrearScope();
        var db = scope.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
        var id = await Preparar(db);
        async Task<string> Cerrar()
        {
            await using var otro = bd.CrearScope();
            var contexto = otro.ServiceProvider.GetRequiredService<GestionDeBecasDbContext>();
            var repo = otro.ServiceProvider.GetRequiredService<IConsecuencias>();
            await using var tx = await contexto.Database.BeginTransactionAsync();
            var actual = (await repo.Bloquear(id, id, id, default))!;
            var estadoInicial = actual.Propuesta.Estado;
            if (estadoInicial == "Pendiente")
            {
                var decision = Domain.Comun.ContextoDeDecision.Crear(id, "Coordinador", DateTimeOffset.UtcNow, "Revocada").Valor;
                actual.Seguimiento.CerrarConsecuenciaNoAplicable(actual.Propuesta, decision);
                repo.Guardar(actual.Seguimiento);
                await contexto.SaveChangesAsync();
            }
            await tx.CommitAsync();
            return estadoInicial;
        }
        var estados = await Task.WhenAll(Cerrar(), Cerrar());
        Assert.Contains("Pendiente", estados);
        Assert.Contains("NoAplicable", estados);
        Assert.Empty(await db.Set<ReporteFila>().ToArrayAsync());
    }
}

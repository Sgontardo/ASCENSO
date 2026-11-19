using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Evaluacion.Infrastructure.Persistencia;

using Evaluacion = Ascenso.Evaluacion.Domain.Evaluaciones.Evaluacion;

/// <summary>Repositorio del comité: devuelve el agregado completo (con sus miembros).</summary>
internal sealed class ComiteEvaluadorRepository : IComiteEvaluadorRepository
{
    private readonly EvaluacionDbContext _db;

    public ComiteEvaluadorRepository(EvaluacionDbContext db) => _db = db;

    public Task<ComiteEvaluador?> ObtenerDelPrograma(ProgramaId programaId, CancellationToken ct = default) =>
        _db.Comites.SingleOrDefaultAsync(c => c.ProgramaId == programaId, ct);

    public void Agregar(ComiteEvaluador comite) => _db.Comites.Add(comite);
}

/// <summary>Repositorio del ciclo de evaluación: devuelve el agregado con su rúbrica y sus criterios.</summary>
internal sealed class CicloDeEvaluacionRepository : ICicloDeEvaluacionRepository
{
    private readonly EvaluacionDbContext _db;

    public CicloDeEvaluacionRepository(EvaluacionDbContext db) => _db = db;

    public Task<CicloDeEvaluacion?> Obtener(CicloId cicloId, CancellationToken ct = default) =>
        _db.Ciclos.SingleOrDefaultAsync(c => c.Id == cicloId, ct);

    public void Agregar(CicloDeEvaluacion ciclo) => _db.Ciclos.Add(ciclo);
}

internal sealed class EvaluacionRepository : IEvaluacionRepository
{
    private readonly EvaluacionDbContext _db;

    public EvaluacionRepository(EvaluacionDbContext db) => _db = db;

    public async Task<IReadOnlyList<Evaluacion>> ObtenerPendientesDelMiembro(
        UsuarioId miembroId, ProgramaId programaId, CancellationToken ct = default) =>
        await _db.Evaluaciones
            .Where(e => e.EvaluadorId == miembroId && e.ProgramaId == programaId &&
                        (e.Estado == EstadoEvaluacion.Asignada || e.Estado == EstadoEvaluacion.EnBorrador))
            .ToListAsync(ct);
}

/// <summary>Registro de idempotencia de los manejadores locales; se guarda con la unidad de trabajo.</summary>
internal sealed class RegistroDeEventosProcesados : IRegistroDeEventosProcesados
{
    private readonly EvaluacionDbContext _db;
    private readonly IReloj _reloj;

    public RegistroDeEventosProcesados(EvaluacionDbContext db, IReloj reloj)
    {
        _db = db;
        _reloj = reloj;
    }

    public Task<bool> YaFueProcesado(Guid eventoId, string manejador, CancellationToken ct = default) =>
        _db.EventosProcesados.AnyAsync(p => p.EventoId == eventoId && p.Manejador == manejador, ct);

    public Task MarcarProcesado(Guid eventoId, string manejador, CancellationToken ct = default)
    {
        _db.EventosProcesados.Add(new EventoProcesado
        {
            EventoId = eventoId, Manejador = manejador, ProcesadoEn = _reloj.Ahora
        });
        return Task.CompletedTask;
    }
}

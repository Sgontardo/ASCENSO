using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comites;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Ascenso.Evaluacion.Domain.Rankings;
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

    public async Task<IReadOnlyList<ComiteEvaluador>> ObtenerActivosDelMiembro(
        UsuarioId usuarioId, CancellationToken ct = default) =>
        await _db.Comites
            .Where(c => c.Miembros.Any(m => m.UsuarioId == usuarioId && m.EstaActivo))
            .ToListAsync(ct);

    public void Agregar(ComiteEvaluador comite) => _db.Comites.Add(comite);
}

/// <summary>Repositorio del ciclo de evaluación: devuelve el agregado con su rúbrica y sus criterios.</summary>
internal sealed class CicloDeEvaluacionRepository : ICicloDeEvaluacionRepository
{
    private readonly EvaluacionDbContext _db;

    public CicloDeEvaluacionRepository(EvaluacionDbContext db) => _db = db;

    public Task<CicloDeEvaluacion?> Obtener(CicloId cicloId, CancellationToken ct = default) =>
        _db.Ciclos.SingleOrDefaultAsync(c => c.Id == cicloId, ct);

    /// <summary>
    /// Toma la fila del ciclo con FOR SHARE dentro de la transacción en curso y luego carga el agregado: el cierre del
    /// periodo (FOR UPDATE, HU-19) espera a los evaluadores que guardan, envían o declaran (decisión 59 de 18).
    /// </summary>
    public async Task<CicloDeEvaluacion?> ObtenerConPeriodoBloqueado(CicloId cicloId, CancellationToken ct = default)
    {
        await _db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM evaluacion.ciclo_de_evaluacion WHERE ciclo_id = {cicloId.Valor} FOR SHARE", ct);
        return await Obtener(cicloId, ct);
    }

    /// <summary>
    /// Toma la fila del ciclo con FOR UPDATE dentro de la transacción en curso y luego carga el agregado: serializa
    /// el cierre del periodo y la asignación de evaluadores con los comandos de los evaluadores (HU-19, RD-77).
    /// </summary>
    public async Task<CicloDeEvaluacion?> ObtenerParaModificar(CicloId cicloId, CancellationToken ct = default)
    {
        await _db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM evaluacion.ciclo_de_evaluacion WHERE ciclo_id = {cicloId.Valor} FOR UPDATE", ct);
        return await Obtener(cicloId, ct);
    }

    /// <summary>
    /// Ciclos abiertos con fecha límite vencida (&lt;= ahora) y sin alerta previa, tomados con FOR UPDATE para
    /// garantizar una sola alerta por ciclo incluso bajo concurrencia (HU-19 FA-3, RD-78).
    /// </summary>
    public async Task<IReadOnlyList<CicloDeEvaluacion>> ConRevisionVencidaSinAlerta(
        DateTimeOffset ahora, CancellationToken ct = default)
    {
        var estadoAbierto = EstadoPeriodo.Abierto.ToString();
        await _db.Database.ExecuteSqlAsync(
            $"""
            SELECT 1 FROM evaluacion.ciclo_de_evaluacion
            WHERE estado_periodo = {estadoAbierto}
              AND fecha_limite_revision IS NOT NULL
              AND fecha_limite_revision <= {ahora}
              AND vencimiento_notificado_en IS NULL
            FOR UPDATE
            """, ct);

        return await _db.Ciclos
            .Where(c => c.Periodo.Estado == EstadoPeriodo.Abierto
                        && c.Periodo.FechaLimite != null
                        && c.Periodo.FechaLimite.Valor <= ahora
                        && c.VencimientoNotificadoEn == null)
            .ToListAsync(ct);
    }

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

    public async Task<IReadOnlyList<Evaluacion>> ObtenerPendientesDelEvaluador(
        UsuarioId evaluadorId, CancellationToken ct = default) =>
        await _db.Evaluaciones
            .Where(e => e.EvaluadorId == evaluadorId &&
                        (e.Estado == EstadoEvaluacion.Asignada || e.Estado == EstadoEvaluacion.EnBorrador))
            .ToListAsync(ct);

    public Task<Evaluacion?> ObtenerPorId(EvaluacionId evaluacionId, CancellationToken ct = default) =>
        _db.Evaluaciones.SingleOrDefaultAsync(e => e.Id == evaluacionId, ct);

    /// <summary>
    /// Toma la fila de la evaluación con FOR UPDATE dentro de la transacción en curso y luego la carga: un segundo
    /// comando sobre la misma evaluación espera y ve lo que dejó el primero (HU-18 FA-5, RD-70, decisión 58 de 18).
    /// </summary>
    public async Task<Evaluacion?> ObtenerParaModificar(EvaluacionId evaluacionId, CancellationToken ct = default)
    {
        await _db.Database.ExecuteSqlAsync(
            $"SELECT 1 FROM evaluacion.evaluacion WHERE id = {evaluacionId.Valor} FOR UPDATE", ct);
        return await ObtenerPorId(evaluacionId, ct);
    }

    public async Task<IReadOnlyList<Evaluacion>> ObtenerDeLasPostulaciones(
        IReadOnlyCollection<PostulacionId> postulaciones, CancellationToken ct = default) =>
        await _db.Evaluaciones.Where(e => postulaciones.Contains(e.PostulacionId)).ToListAsync(ct);

    /// <summary>RD-52: evaluadores con una evaluación del postulante Anulada por conflicto en el mismo ciclo.</summary>
    public async Task<IReadOnlySet<UsuarioId>> MiembrosConConflictoCon(
        PostulanteId postulanteId, CicloId cicloId, CancellationToken ct = default) =>
        (await _db.Evaluaciones.AsNoTracking()
            .Where(e => e.PostulanteId == postulanteId && e.CicloId == cicloId &&
                        e.Estado == EstadoEvaluacion.Anulada && e.MotivoDeAnulacion == MotivoDeAnulacion.Conflicto)
            .Select(e => e.EvaluadorId)
            .Distinct()
            .ToListAsync(ct))
        .ToHashSet();

    public void Agregar(Evaluacion evaluacion) => _db.Evaluaciones.Add(evaluacion);

    /// <summary>
    /// Adicionales Asignadas o En borrador con la fecha propia vencida (&lt;= ahora) y sin aviso previo, tomadas con
    /// FOR UPDATE para que dos ejecuciones del proceso no avisen dos veces (HU-22 FA-4, RD-94).
    /// </summary>
    public async Task<IReadOnlyList<Evaluacion>> AdicionalesVencidasSinAlerta(
        DateTimeOffset ahora, CancellationToken ct = default)
    {
        var estadoAsignada = EstadoEvaluacion.Asignada.ToString();
        var estadoEnBorrador = EstadoEvaluacion.EnBorrador.ToString();
        await _db.Database.ExecuteSqlAsync(
            $"""
            SELECT 1 FROM evaluacion.evaluacion
            WHERE es_adicional = true
              AND estado IN ({estadoAsignada}, {estadoEnBorrador})
              AND fecha_limite_adicional IS NOT NULL
              AND fecha_limite_adicional <= {ahora}
              AND vencimiento_notificado_en IS NULL
            FOR UPDATE
            """, ct);

        return await _db.Evaluaciones
            .Where(e => e.EsAdicional
                        && (e.Estado == EstadoEvaluacion.Asignada || e.Estado == EstadoEvaluacion.EnBorrador)
                        && e.FechaLimiteAdicional != null
                        && e.FechaLimiteAdicional.Valor <= ahora
                        && e.VencimientoNotificadoEn == null)
            .ToListAsync(ct);
    }
}

internal sealed class RankingRepository : IRankingRepository
{
    private readonly EvaluacionDbContext _db;

    public RankingRepository(EvaluacionDbContext db) => _db = db;

    public Task<Ranking?> ObtenerDelCiclo(CicloId cicloId, CancellationToken ct = default) =>
        _db.Rankings.SingleOrDefaultAsync(r => r.CicloId == cicloId, ct);

    public void Agregar(Ranking ranking) => _db.Rankings.Add(ranking);
}

internal sealed class ListaDeEsperaRepository : IListaDeEsperaRepository
{
    private readonly EvaluacionDbContext _db;

    public ListaDeEsperaRepository(EvaluacionDbContext db) => _db = db;

    public Task<ListaDeEspera?> ObtenerDelCiclo(CicloId cicloId, CancellationToken ct = default) =>
        _db.ListasDeEspera.SingleOrDefaultAsync(l => l.CicloId == cicloId, ct);

    public async Task<IReadOnlyList<CicloId>> ObtenerCiclosConListaVencidaSinCerrar(
        DateOnly hoy, CancellationToken ct = default)
    {
        // La vigencia es un owned type con conversión; se filtra en SQL para aprovechar el índice
        // (esta_cerrada, vigencia_hasta) (HU-25 RD-105, RD-110).
        var ids = await _db.Database.SqlQueryRaw<Guid>(
                """
                SELECT ciclo_id AS "Value"
                FROM evaluacion.lista_de_espera
                WHERE NOT esta_cerrada AND vigencia_hasta <= {0}
                """, hoy)
            .ToListAsync(ct);

        return ids.Select(id => new CicloId(id)).ToList();
    }

    public void Agregar(ListaDeEspera lista) => _db.ListasDeEspera.Add(lista);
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

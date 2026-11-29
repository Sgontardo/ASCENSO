using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Application.ListasDeEspera;
using Ascenso.Evaluacion.Application.MisEvaluaciones;
using Ascenso.Evaluacion.Application.Comites;
using Ascenso.Evaluacion.Application.Evaluaciones;
using Ascenso.Evaluacion.Application.Rankings;
using Ascenso.Evaluacion.Application.Rubricas;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Evaluaciones;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Evaluacion.Infrastructure.Persistencia;

/// <summary>Lado de lectura (CQRS): proyecciones sin seguimiento de cambios, directo a DTOs.</summary>
internal sealed class LecturaDelComite : ILecturaDelComite
{
    private readonly EvaluacionDbContext _db;

    public LecturaDelComite(EvaluacionDbContext db) => _db = db;

    public async Task<ComiteDto?> ObtenerComite(ProgramaId programaId, CancellationToken ct = default)
    {
        var fila = await _db.Comites.AsNoTracking()
            .Where(c => c.ProgramaId == programaId)
            .Select(c => new
            {
                c.JefaturaId,
                Miembros = c.Miembros.Select(m => new { m.UsuarioId, m.Nombre, m.Tipo, m.EstaActivo }).ToList()
            })
            .SingleOrDefaultAsync(ct);

        if (fila is null)
            return null;

        var miembros = fila.Miembros
            .OrderByDescending(m => m.EstaActivo)
            .ThenBy(m => m.Nombre)
            .Select(m => new MiembroDto(m.UsuarioId.Valor, m.Nombre, m.Tipo.ToString(), m.EstaActivo,
                fila.JefaturaId == m.UsuarioId))
            .ToList();

        var activos = miembros.Count(m => m.Activo);
        return new ComiteDto(programaId.Valor, fila.JefaturaId?.Valor,
            activos >= Domain.Comites.ComiteEvaluador.MinimoDeMiembrosActivos, miembros);
    }
}

internal sealed class LecturaDeEvaluaciones : ILecturaDeEvaluaciones
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeEvaluaciones(EvaluacionDbContext db) => _db = db;

    public Task<IReadOnlyList<EvaluacionDelEvaluador>> DelEvaluador(UsuarioId evaluadorId, CancellationToken ct = default) =>
        new LecturaDeEvaluacionesDelEvaluador(_db).Consultar(evaluadorId, null, incluirAnuladas: false, ct);

    /// <summary>Las notas de la evaluación propia; el filtro por evaluador impide leer las de otros (RD-56, RD-69).</summary>
    public async Task<NotasDeMiEvaluacionDto?> NotasDe(
        UsuarioId evaluadorId, EvaluacionId evaluacionId, CancellationToken ct = default)
    {
        var evaluacion = await _db.Evaluaciones.AsNoTracking()
            .SingleOrDefaultAsync(e => e.Id == evaluacionId && e.EvaluadorId == evaluadorId, ct);
        return evaluacion is null
            ? null
            : new NotasDeMiEvaluacionDto(
                evaluacion.Id.Valor,
                evaluacion.Estado.ToString(),
                evaluacion.Notas.Select(n => new NotaDto(n.CriterioId.Valor, n.Puntuacion, n.Comentario?.Texto)).ToList(),
                evaluacion.Puntaje?.Valor,
                evaluacion.BorradorGuardadoEn,
                evaluacion.EnviadaEn);
    }

    public async Task<EvaluacionDelEvaluador?> UnaDelEvaluador(
        UsuarioId evaluadorId, EvaluacionId evaluacionId, CancellationToken ct = default) =>
        (await new LecturaDeEvaluacionesDelEvaluador(_db).Consultar(evaluadorId, evaluacionId, incluirAnuladas: true, ct))
        .SingleOrDefault();

    /// <summary>
    /// Evaluaciones Anuladas del programa cuya postulación todavía está por debajo de su mínimo de válidas: dos, o
    /// una con excepción de evaluador único. Al reasignar, dejan de aparecer (RD-54).
    /// </summary>
    public async Task<IReadOnlyList<EvaluacionPorReasignarDto>> QueRequierenReasignacion(
        ProgramaId programaId, CancellationToken ct = default)
    {
        var anuladas = await _db.Evaluaciones.AsNoTracking()
            .Where(e => e.ProgramaId == programaId && e.Estado == EstadoEvaluacion.Anulada)
            .OrderByDescending(e => e.AnuladaEn)
            .Select(e => new { e.Id, e.CicloId, e.PostulacionId, e.EvaluadorId, e.MotivoDeAnulacion, e.AnuladaEn })
            .ToListAsync(ct);
        if (anuladas.Count == 0)
            return Array.Empty<EvaluacionPorReasignarDto>();

        var postulaciones = anuladas.Select(e => e.PostulacionId).Distinct().ToList();
        var validas = await _db.Evaluaciones.AsNoTracking()
            .Where(e => postulaciones.Contains(e.PostulacionId) && e.Estado != EstadoEvaluacion.Anulada)
            .GroupBy(e => e.PostulacionId)
            .Select(g => new { PostulacionId = g.Key, Cantidad = g.Count() })
            .ToDictionaryAsync(g => g.PostulacionId, g => g.Cantidad, ct);

        var ciclos = anuladas.Select(e => e.CicloId).Distinct().ToList();
        var conExcepcion = (await _db.Ciclos.AsNoTracking()
                .Where(c => ciclos.Contains(c.Id))
                .SelectMany(c => c.Excepciones.Select(x => x.PostulacionId))
                .ToListAsync(ct))
            .ToHashSet();

        return anuladas
            .Where(e => new SituacionDeLaPostulacion(
                validas.GetValueOrDefault(e.PostulacionId),
                Anuladas: 1,
                conExcepcion.Contains(e.PostulacionId)
                    ? CicloDeEvaluacion.MinimoConExcepcion
                    : CicloDeEvaluacion.MinimoDeEvaluaciones).RequiereReasignacion)
            .Select(e => new EvaluacionPorReasignarDto(
                e.Id.Valor, e.PostulacionId.Valor, e.EvaluadorId.Valor,
                e.MotivoDeAnulacion?.ToString() ?? string.Empty, e.AnuladaEn ?? default))
            .ToList();
    }
}

/// <summary>Lectura de las evaluaciones de un evaluador (HU-17): su bandeja y cada evaluación, con el periodo del ciclo.</summary>
internal sealed class LecturaDeEvaluacionesDelEvaluador
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeEvaluacionesDelEvaluador(EvaluacionDbContext db) => _db = db;

    public async Task<IReadOnlyList<EvaluacionDelEvaluador>> Consultar(
        UsuarioId evaluadorId, EvaluacionId? evaluacionId, bool incluirAnuladas, CancellationToken ct)
    {
        var consulta = _db.Evaluaciones.AsNoTracking().Where(e => e.EvaluadorId == evaluadorId);
        if (evaluacionId is { } id)
            consulta = consulta.Where(e => e.Id == id);
        if (!incluirAnuladas)
            consulta = consulta.Where(e => e.Estado != EstadoEvaluacion.Anulada);

        var filas = await consulta
            .OrderBy(e => e.AsignadaEn)
            .Select(e => new
            {
                e.Id, e.ProgramaId, e.CicloId, e.PostulacionId, e.Estado, e.EsAdicional,
                FechaLimiteAdicional = e.FechaLimiteAdicional == null ? (DateTimeOffset?)null : e.FechaLimiteAdicional.Valor,
                TieneConflicto = e.Declaracion == null ? (bool?)null : e.Declaracion.TieneConflicto,
                DeclaradaEn = e.Declaracion == null ? (DateTimeOffset?)null : e.Declaracion.DeclaradaEn
            })
            .ToListAsync(ct);
        if (filas.Count == 0)
            return Array.Empty<EvaluacionDelEvaluador>();

        var ciclos = filas.Select(f => f.CicloId).Distinct().ToList();
        var periodos = (await _db.Ciclos.AsNoTracking().Where(c => ciclos.Contains(c.Id)).ToListAsync(ct))
            .ToDictionary(c => c.Id, c => c.Periodo);

        return filas.Select(f =>
            {
                var periodo = periodos.GetValueOrDefault(f.CicloId);
                return new EvaluacionDelEvaluador(f.Id, f.ProgramaId, f.CicloId, f.PostulacionId, f.Estado,
                    f.TieneConflicto, f.DeclaradaEn, periodo?.FechaLimite?.Valor, periodo?.EstaCerrado ?? false,
                    f.EsAdicional, f.FechaLimiteAdicional);
            })
            .ToList();
    }
}

/// <summary>Lectura de la asignación de evaluadores (HU-16): estado del ciclo y conteos por postulación.</summary>
internal sealed class LecturaDeAsignaciones : ILecturaDeAsignaciones
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeAsignaciones(EvaluacionDbContext db) => _db = db;

    public async Task<CicloEnAsignacion?> ObtenerCiclo(CicloId cicloId, CancellationToken ct = default)
    {
        var ciclo = await _db.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == cicloId, ct);
        return ciclo is null
            ? null
            : new CicloEnAsignacion(
                ciclo.Rubrica.Estado.ToString(),
                ciclo.Periodo.Estado.ToString(),
                ciclo.Periodo.FechaLimite?.Valor,
                ciclo.Excepciones.Select(e => e.PostulacionId).ToHashSet());
    }

    public async Task<IReadOnlyDictionary<PostulacionId, ConteoDeEvaluaciones>> ContarPorPostulacion(
        CicloId cicloId, CancellationToken ct = default) =>
        await _db.Evaluaciones.AsNoTracking()
            .Where(e => e.CicloId == cicloId)
            .GroupBy(e => e.PostulacionId)
            .Select(g => new
            {
                PostulacionId = g.Key,
                Validas = g.Count(e => e.Estado != EstadoEvaluacion.Anulada),
                Anuladas = g.Count(e => e.Estado == EstadoEvaluacion.Anulada)
            })
            .ToDictionaryAsync(g => g.PostulacionId, g => new ConteoDeEvaluaciones(g.Validas, g.Anuladas), ct);
}

/// <summary>Lectura de las rúbricas (HU-15): la del ciclo y la del ciclo anterior para copiar (RD-45).</summary>
internal sealed class LecturaDeRubricas : ILecturaDeRubricas
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeRubricas(EvaluacionDbContext db) => _db = db;

    public async Task<RubricaDto?> ObtenerRubrica(CicloId cicloId, CancellationToken ct = default)
    {
        var ciclo = await _db.Ciclos.AsNoTracking().SingleOrDefaultAsync(c => c.Id == cicloId, ct);
        return ciclo is null ? null : RubricaDto.Desde(ciclo, hayRubricaAnterior: false);
    }

    public async Task<RubricaAnteriorDto?> ObtenerRubricaAnterior(
        ProgramaId programaId, DateTimeOffset aperturaDelCicloActual, CancellationToken ct = default)
    {
        var anterior = await Anteriores(programaId, aperturaDelCicloActual)
            .OrderByDescending(c => c.AperturaDelCiclo)
            .FirstOrDefaultAsync(ct);
        if (anterior is null)
            return null;

        var rubrica = RubricaDto.Desde(anterior, hayRubricaAnterior: false);
        return new RubricaAnteriorDto(rubrica.CicloId, rubrica.Estado, rubrica.Criterios,
            rubrica.UmbralDeDiscrepancia ?? 0m, rubrica.PuntajeMinimoDeAprobacion);
    }

    public Task<bool> HayRubricaAnterior(
        ProgramaId programaId, DateTimeOffset aperturaDelCicloActual, CancellationToken ct = default) =>
        Anteriores(programaId, aperturaDelCicloActual).AnyAsync(ct);

    /// <summary>Ciclos del programa abiertos antes que el actual, con una rúbrica Vigente o Congelada.</summary>
    private IQueryable<CicloDeEvaluacion> Anteriores(ProgramaId programaId, DateTimeOffset aperturaDelCicloActual) =>
        _db.Ciclos.AsNoTracking().Where(c =>
            c.ProgramaId == programaId
            && c.AperturaDelCiclo < aperturaDelCicloActual
            && c.Rubrica.Estado != EstadoRubrica.Borrador);
}

/// <summary>Lectura de las evaluaciones de un ciclo para el cierre, el avance, la alerta y el comité (HU-19).</summary>
internal sealed class LecturaDeRevision : ILecturaDeRevision
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeRevision(EvaluacionDbContext db) => _db = db;

    public async Task<IReadOnlyList<EvaluacionEnRevision>> EvaluacionesDelCiclo(
        CicloId cicloId, CancellationToken ct = default)
    {
        var filas = await _db.Evaluaciones.AsNoTracking()
            .Where(e => e.CicloId == cicloId)
            .ToListAsync(ct);

        return filas
            .Select(e => new EvaluacionEnRevision(
                e.Id,
                e.PostulacionId,
                e.EvaluadorId,
                e.Estado,
                e.Puntaje?.Valor,
                e.Notas.Select(n => new NotaEnRevision(n.CriterioId, n.Puntuacion, n.Comentario?.Texto)).ToList()))
            .ToList();
    }
}

/// <summary>Lectura del ranking del ciclo sin tracking (HU-20, CQRS).</summary>
internal sealed class LecturaDeRanking : ILecturaDeRanking
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeRanking(EvaluacionDbContext db) => _db = db;

    public async Task<RankingDto?> Obtener(CicloId cicloId, CancellationToken ct = default)
    {
        var ranking = await _db.Rankings.AsNoTracking().SingleOrDefaultAsync(r => r.CicloId == cicloId, ct);
        return ranking is null ? null : RankingDto.Desde(ranking);
    }
}

/// <summary>
/// Lectura de la lista de espera sin tracking (HU-24 FA-4, CQRS): posición, postulante, puntaje, monto, estado y
/// vigencia; las entradas llamadas se separan para trazabilidad (RD-104).
/// </summary>
internal sealed class LecturaDeListaDeEspera : ILecturaDeListaDeEspera
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeListaDeEspera(EvaluacionDbContext db) => _db = db;

    public async Task<ListaDeEsperaDto?> Obtener(CicloId cicloId, DateOnly hoy, CancellationToken ct = default)
    {
        var lista = await _db.ListasDeEspera.AsNoTracking()
            .Where(l => l.CicloId == cicloId)
            .Select(l => new
            {
                l.CicloId,
                l.ProgramaId,
                l.Vigencia,
                l.EstaCerrada,
                Entradas = l.Entradas
                    .OrderBy(e => e.Posicion)
                    .Select(e => new
                    {
                        e.PostulacionId,
                        e.PostulanteId,
                        e.NombreDelPostulante,
                        e.Posicion,
                        e.PuntajeConsolidado,
                        e.MontoEstimado,
                        e.Estado,
                        e.PropuestaEn,
                        e.MontoLiberadoPropuesta
                    })
                    .ToList()
            })
            .SingleOrDefaultAsync(ct);

        if (lista is null)
            return null;

        var estado = lista.EstaCerrada
            ? "Cerrada"
            : lista.Vigencia.Vencio(hoy) ? "Vencida" : "Vigente";

        var entradas = lista.Entradas.Select(e => new EntradaDeListaDeEsperaDto(
            e.PostulacionId.Valor,
            e.PostulanteId.Valor,
            e.NombreDelPostulante,
            e.Posicion,
            e.PuntajeConsolidado.Valor,
            e.MontoEstimado.Valor,
            e.Estado.ToString(),
            e.PropuestaEn,
            e.MontoLiberadoPropuesta?.Valor)).ToList();

        return new ListaDeEsperaDto(
            lista.CicloId.Valor,
            lista.ProgramaId.Valor,
            lista.Vigencia.Hasta,
            estado,
            entradas.Where(e => e.Estado == nameof(EstadoDeEntradaEnListaDeEspera.EnEspera)
                                || e.Estado == nameof(EstadoDeEntradaEnListaDeEspera.Propuesta)).ToList(),
            entradas.Where(e => e.Estado == nameof(EstadoDeEntradaEnListaDeEspera.Llamada)).ToList(),
            entradas.Where(e => e.Estado == nameof(EstadoDeEntradaEnListaDeEspera.Rechazada)).ToList());
    }
}

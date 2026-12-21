using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.Rankings;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Evaluacion.Infrastructure.Persistencia;

/// <summary>
/// Lectura sin tracking (CQRS) de los documentos de auditoría del Área 2: acta del ranking Emitido y decisión de
/// caso límite resuelto. No proyecta identificación ni datos socioeconómicos (RD-25).
/// </summary>
internal sealed class LecturaDeAuditoria : ILecturaDeAuditoria
{
    private readonly EvaluacionDbContext _db;

    public LecturaDeAuditoria(EvaluacionDbContext db) => _db = db;

    public async Task<ActaDelComite?> ObtenerActaDelComite(Guid cicloId, CancellationToken ct = default)
    {
        var ciclo = new CicloId(cicloId);
        var ranking = await _db.Rankings.AsNoTracking()
            .SingleOrDefaultAsync(r => r.CicloId == ciclo && r.Estado == EstadoRanking.Emitido, ct);
        if (ranking is null)
            return null;

        return new ActaDelComite(
            ranking.CicloId.Valor,
            ranking.ProgramaId.Valor,
            ranking.ConsolidadoEn,
            ranking.EmitidoEn,
            ranking.Condiciones.CupoDelCiclo,
            ranking.Condiciones.PresupuestoDisponible.Valor,
            ranking.LineaDeCorte.UltimaPosicionDentro,
            ranking.LineaDeCorte.CupoUsado,
            ranking.LineaDeCorte.PresupuestoUsado.Valor,
            ranking.Posiciones
                .OrderBy(p => p.Posicion)
                .Select(p => new PosicionDelActa(
                    p.Posicion,
                    p.PostulacionId.Valor,
                    p.PuntajeConsolidado.Valor,
                    p.Ubicacion.ToString()))
                .ToList(),
            ranking.Posiciones.Count(p => p.Discrepancia is { Resuelta: true }),
            ranking.CasosLimite.Count(c => c.Resuelto));
    }

    public async Task<CasoLimiteDelComite?> ObtenerCasoLimiteResuelto(Guid casoLimiteId, CancellationToken ct = default)
    {
        var id = new CasoLimiteId(casoLimiteId);
        var rankings = await _db.Rankings.AsNoTracking()
            .Where(r => r.CasosLimite.Any(c => c.Id == id))
            .ToListAsync(ct);
        var ranking = rankings.SingleOrDefault(r => r.CasosLimite.Any(c => c.Id == id));
        var caso = ranking?.CasosLimite.SingleOrDefault(c => c.Id == id && c.Resuelto);
        if (ranking is null || caso is null || caso.Resolucion is not { } resolucion)
            return null;

        return new CasoLimiteDelComite(
            caso.Id.Valor,
            ranking.CicloId.Valor,
            ranking.ProgramaId.Valor,
            caso.Tipo.ToString(),
            caso.CuposEnDisputa,
            caso.PresupuestoRestante?.Valor,
            resolucion.DecisorId.Valor,
            resolucion.Rol.ToString(),
            resolucion.ResueltoEn,
            resolucion.Seleccionadas.Select(s => s.Valor).ToList(),
            resolucion.JustificacionGeneral,
            resolucion.JustificacionesPorPostulacion
                .OrderBy(kv => kv.Key.Valor)
                .Select(kv => new JustificacionDeCasoLimite(kv.Key.Valor, kv.Value))
                .ToList());
    }
}

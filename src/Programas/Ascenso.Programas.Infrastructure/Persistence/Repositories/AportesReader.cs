using Ascenso.Programas.Application.Programas.Aportes;
using Microsoft.EntityFrameworkCore;

namespace Ascenso.Programas.Infrastructure.Persistence.Repositories;

/// <summary>
/// HU-29 (CA-29.3): lado de lectura de los aportes. Devuelve DTO con sus ajustes, su neto y los nombres del programa
/// y del donante; nunca entidades de dominio. Los criterios se combinan (Y).
/// </summary>
public sealed class AportesReader : IAportesReader
{
    private readonly BecasDbContext _context;

    public AportesReader(BecasDbContext context) => _context = context;

    public async Task<IReadOnlyList<AporteConAjustesDto>> ObtenerAsync(CriterioDeAportes criterio, CancellationToken ct = default)
    {
        var consulta = _context.Aportes.AsNoTracking();
        if (criterio.DonanteId is { } donanteId) consulta = consulta.Where(a => a.DonanteId == donanteId);
        if (criterio.ProgramaId is { } programaId) consulta = consulta.Where(a => a.ProgramaId == programaId);
        if (criterio.PeriodoAcademicoId is { } periodoId) consulta = consulta.Where(a => a.PeriodoAcademicoId == periodoId);

        var aportes = await consulta.ToListAsync(ct);
        if (aportes.Count == 0) return [];

        var aportesIds = aportes.Select(a => a.Id).ToList();
        var ajustes = (await _context.AjustesDeAporte.AsNoTracking()
                .Where(a => aportesIds.Contains(a.AporteOriginalId))
                .ToListAsync(ct))
            .ToLookup(a => a.AporteOriginalId);

        var programasIds = aportes.Select(a => a.ProgramaId).Distinct().ToList();
        var programas = (await _context.Programas.AsNoTracking()
                .Where(p => programasIds.Contains(p.Id))
                .Select(p => new { p.Id, p.Nombre })
                .ToListAsync(ct))
            .ToDictionary(p => p.Id, p => p.Nombre.Valor);

        var donantesIds = aportes.Select(a => a.DonanteId).Distinct().ToList();
        var donantes = (await _context.Donantes.AsNoTracking()
                .Where(d => donantesIds.Contains(d.Id))
                .Select(d => new { d.Id, d.Nombre })
                .ToListAsync(ct))
            .ToDictionary(d => d.Id, d => d.Nombre.Valor);

        return aportes
            .OrderBy(a => a.FechaDelAporte)
            .Select(a =>
            {
                var suyos = ajustes[a.Id].OrderBy(j => j.RegistradoEn)
                    .Select(j => new AjusteDto(j.Id, j.Monto.Valor, j.Justificacion.Valor, j.RegistradoEn))
                    .ToList();
                return new AporteConAjustesDto(
                    a.Id, a.ProgramaId, programas.GetValueOrDefault(a.ProgramaId, string.Empty),
                    a.DonanteId, donantes.GetValueOrDefault(a.DonanteId),
                    a.PeriodoAcademicoId, a.Monto.Valor, a.FechaDelAporte, a.ReferenciaDelAcuerdo,
                    suyos, a.Monto.Valor + suyos.Sum(j => j.Monto));
            })
            .ToList();
    }
}

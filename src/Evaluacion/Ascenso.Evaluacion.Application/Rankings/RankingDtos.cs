using Ascenso.Evaluacion.Application.Rankings.CasosLimite;
using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Application.Rankings;

public sealed record LineaDeCorteDto(int UltimaPosicionDentro, int CupoUsado, decimal PresupuestoUsado);

/// <summary>
/// Posición del ranking expuesta por la API (HU-20, HU-21 CA-21.5).
/// <paramref name="EnDiscrepancia"/> es una marca derivada de la discrepancia sin resolver, no un estado de la
/// postulación (RD-90): si la discrepancia está dentro del umbral o ya fue resuelta, vale <c>false</c>.
/// </summary>
public sealed record PosicionEnRankingDto(
    int Posicion,
    Guid PostulacionId,
    Guid PostulanteId,
    string NombreDelPostulante,
    decimal PuntajeConsolidado,
    decimal MontoEstimado,
    decimal? Discrepancia,
    bool DiscrepanciaResuelta,
    bool EnDiscrepancia,
    string Ubicacion);

public sealed record CasoLimiteDto(
    Guid CasoLimiteId,
    string Tipo,
    IReadOnlyList<Guid> PostulacionesInvolucradas,
    int? CuposEnDisputa,
    decimal? PresupuestoRestante,
    bool Resuelto,
    bool BloqueaEmision,
    ResolucionDeCasoLimiteDto? Resolucion);

public sealed record RankingDto(
    Guid CicloId,
    string Estado,
    int CupoDelCiclo,
    decimal PresupuestoDisponible,
    LineaDeCorteDto LineaDeCorte,
    int CupoRestante,
    decimal PresupuestoRestante,
    string? Alerta,
    DateOnly? VigenciaListaDeEspera,
    DateTimeOffset ConsolidadoEn,
    DateTimeOffset? EmitidoEn,
    bool PuedeEmitirse,
    IReadOnlyList<PosicionEnRankingDto> Posiciones,
    IReadOnlyList<CasoLimiteDto> CasosLimite)
{
    public static RankingDto Desde(Ranking r)
    {
        var cupoRestante = Math.Max(0, r.Condiciones.CupoDelCiclo - r.LineaDeCorte.CupoUsado);
        var presRestante = Math.Max(0m, r.Condiciones.PresupuestoDisponible.Valor - r.LineaDeCorte.PresupuestoUsado.Valor);

        return new RankingDto(
            r.CicloId.Valor,
            r.Estado.ToString(),
            r.Condiciones.CupoDelCiclo,
            r.Condiciones.PresupuestoDisponible.Valor,
            new LineaDeCorteDto(r.LineaDeCorte.UltimaPosicionDentro, r.LineaDeCorte.CupoUsado, r.LineaDeCorte.PresupuestoUsado.Valor),
            cupoRestante,
            presRestante,
            r.Alerta,
            r.VigenciaListaDeEspera?.Hasta,
            r.ConsolidadoEn,
            r.EmitidoEn,
            r.PuedeEmitirse,
            r.Posiciones.OrderBy(p => p.Posicion).Select(p => new PosicionEnRankingDto(
                p.Posicion,
                p.PostulacionId.Valor,
                p.PostulanteId.Valor,
                p.NombreDelPostulante,
                p.PuntajeConsolidado.Valor,
                p.MontoEstimado.Valor,
                p.Discrepancia?.Diferencia,
                p.Discrepancia?.Resuelta ?? false,
                p.TieneDiscrepanciaSinResolver,
                p.Ubicacion.ToString())).ToList(),
            r.CasosLimite.Select(c => new CasoLimiteDto(
                c.Id.Valor,
                c.Tipo.ToString(),
                c.PostulacionesInvolucradas.Select(id => id.Valor).ToList(),
                c.CuposEnDisputa,
                c.PresupuestoRestante?.Valor,
                c.Resuelto,
                c.BloqueaEmision,
                c.Resolucion is { } resolucion ? ResolucionDeCasoLimiteDto.Desde(resolucion) : null)).ToList());
    }
}

public sealed record RankingEmitidoDto(
    Guid CicloId,
    int UltimaPosicionDentro,
    int CupoUsado,
    decimal PresupuestoUsado,
    int Seleccionadas,
    int EnListaDeEspera,
    int RechazadasPorMinimo,
    DateOnly VigenciaListaDeEspera,
    DateTimeOffset EmitidoEn);

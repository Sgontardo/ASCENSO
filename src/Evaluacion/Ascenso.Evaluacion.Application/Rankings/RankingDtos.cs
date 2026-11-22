using Ascenso.Evaluacion.Domain.Rankings;

namespace Ascenso.Evaluacion.Application.Rankings;

public sealed record LineaDeCorteDto(int UltimaPosicionDentro, int CupoUsado, decimal PresupuestoUsado);

public sealed record PosicionEnRankingDto(
    int Posicion,
    Guid PostulacionId,
    Guid PostulanteId,
    string NombreDelPostulante,
    decimal PuntajeConsolidado,
    decimal MontoEstimado,
    decimal? Discrepancia,
    bool DiscrepanciaResuelta,
    string Ubicacion);

public sealed record CasoLimiteDto(
    Guid CasoLimiteId,
    string Tipo,
    IReadOnlyList<Guid> PostulacionesInvolucradas,
    int? CuposEnDisputa,
    decimal? PresupuestoRestante,
    bool Resuelto,
    bool BloqueaEmision);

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
                p.Ubicacion.ToString())).ToList(),
            r.CasosLimite.Select(c => new CasoLimiteDto(
                c.Id.Valor,
                c.Tipo.ToString(),
                c.PostulacionesInvolucradas.Select(id => id.Valor).ToList(),
                c.CuposEnDisputa,
                c.PresupuestoRestante?.Valor,
                c.Resuelto,
                c.BloqueaEmision)).ToList());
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

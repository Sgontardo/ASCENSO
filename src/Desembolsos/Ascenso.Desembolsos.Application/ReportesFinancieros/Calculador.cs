using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;
namespace Ascenso.Desembolsos.Application.ReportesFinancieros;

public record Criterios(Guid[]? Programas, string[] Periodos, Guid? Donante, bool Exportar, string? Formato)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Grande => Programas is not { Length: 1 } || Periodos.Length > 1;
    [System.Text.Json.Serialization.JsonIgnore]
    public string? FormatoNormalizado => Formato?.Trim().ToUpperInvariant();
    [System.Text.Json.Serialization.JsonIgnore]
    public bool Valido => Periodos is { Length: > 0 } && Periodos.All(p => PeriodoAcademico.Crear(p).EsExito)
        && Periodos.Select(p => PeriodoAcademico.Crear(p).Valor).Distinct().Count() == Periodos.Length && Programas?.Contains(Guid.Empty) != true
        && (Programas == null || Programas.Distinct().Count() == Programas.Length)
        && Donante != Guid.Empty
        && ((Exportar && FormatoNormalizado is "CSV" or "PDF") || (!Exportar && Formato is null));
}

public record Aporte(Guid DonanteId, string Nombre, decimal Neto);
public record Presupuesto(Guid ProgramaId, string Nombre, string Periodo, string Moneda, decimal Total,
    decimal OfertasEmitidas, decimal BecasSinDesembolsar, decimal RenovacionesPendientes,
    decimal? LiberadoPorRevocacion, Aporte[] Aportes)
{
    public decimal Comprometido => OfertasEmitidas + BecasSinDesembolsar + RenovacionesPendientes;
}
public record CifrasLocales(decimal Desembolsado, Dictionary<string, int> BecasPorEstadoActual,
    Dictionary<string, decimal> PendientePorEstado, int PendientesDeResolver, decimal MontoPorResolver,
    Dictionary<string, decimal>? PendientePorEstadoDeBeca = null);
public record ReporteFinancieroDto(Presupuesto Presupuesto, CifrasLocales Local)
{
    public decimal Disponible => Presupuesto.Total - Presupuesto.Comprometido - Local.Desembolsado;
}

public static class Calculador
{
    public static ReporteFinancieroDto? Consolidar(Presupuesto p, CifrasLocales local, Guid? donante)
    {
        var aportes = p.Aportes.Where(a => donante == null || a.DonanteId == donante).ToArray();
        if (aportes.Length == 0 && (donante != null || local.BecasPorEstadoActual.Count == 0 &&
            local.Desembolsado == 0 && local.PendientePorEstado.Count == 0)) return null;
        return new(p with { Aportes = aportes }, local);
    }
}

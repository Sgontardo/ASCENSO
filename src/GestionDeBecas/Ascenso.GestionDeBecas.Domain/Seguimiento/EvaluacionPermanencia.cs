using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
namespace Ascenso.GestionDeBecas.Domain.Seguimiento;

public record Incumplimiento(string Nombre, string Esperado, string Obtenido);
public record EvaluacionPermanencia(Guid Id, Guid SeguimientoId, Guid ReporteId, DateTimeOffset EvaluadaEn,
    ResultadoDeCondicion[] Resultados, ConsecuenciaDePermanencia? Consecuencia, bool Discrepancia)
{
    public string Resultado => Resultados.All(x => x.Cumple) ? "Cumple" : "NoCumple";
    public bool Incidencia => Resultados.Any(x => !x.Cumple && x.Condicion.Consecuencia == null);
    public Incumplimiento[] Incumplidas => Resultados.Where(x => !x.Cumple).Select(x =>
    {
        var c = x.Condicion;
        var escala = c.EsPromedioMinimo ? "/20" : "";
        var esperado = c.Tipo switch
        {
            TipoDeCondicion.Numero => string.Join(" y ", new[] {
                c.Minimo == null ? null : $"≥ {c.Minimo}{escala}",
                c.Maximo == null ? null : $"≤ {c.Maximo}{escala}" }.OfType<string>()),
            TipoDeCondicion.SiNo => c.ValorEsperado == false ? "No" : "Sí",
            _ => "Presente"
        };
        var obtenido = x.Valor switch
        {
            { Numero: decimal n } => $"{n}{escala}",
            { SiNo: bool b } => b ? "Sí" : "No",
            _ => "Ausente"
        };
        return new Incumplimiento(c.Nombre, esperado, obtenido);
    }).ToArray();
}

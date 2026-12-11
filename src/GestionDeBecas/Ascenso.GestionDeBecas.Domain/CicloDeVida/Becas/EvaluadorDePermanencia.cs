namespace Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;

public enum TipoDeCondicion
{
    Numero = 1,
    SiNo = 2,
    Archivo = 3,
    Texto = 4,
}

public enum ConsecuenciaDePermanencia
{
    LlamadoDeAtencion = 1,
    Suspension = 2,
    Revocacion = 3,
}

public sealed record ReglaDePermanencia(string Nombre, TipoDeCondicion Tipo, bool Obligatoria, bool EsPromedioMinimo,
    decimal? Minimo, decimal? Maximo, ConsecuenciaDePermanencia? Consecuencia);

public sealed record ValorAcademico(decimal? Numero = null, bool? SiNo = null, string? Texto = null,
    string? Archivo = null);

public sealed record ResultadoDeCondicion(ReglaDePermanencia Condicion, ValorAcademico? Valor, bool Cumple);

public sealed record ResultadoDePermanencia(EvaluacionAcademicaVigente Evaluacion,
    IReadOnlyList<ResultadoDeCondicion> Condiciones, ConsecuenciaDePermanencia? Consecuencia);

public static class EvaluadorDePermanencia
{
    public static ResultadoDePermanencia? Evaluar(Beca beca, Guid periodoAcademicoId, decimal promedio,
        IReadOnlyList<ReglaDePermanencia> condiciones, IReadOnlyDictionary<string, ValorAcademico> valores,
        bool hayConsecuenciaPendiente)
    {
        if (periodoAcademicoId != beca.PeriodoAcademicoId || promedio is < 0 or > 20
            || condiciones.Count(c => c.EsPromedioMinimo && c.Tipo == TipoDeCondicion.Numero && c.Minimo.HasValue) != 1
            || condiciones.Any(c => c.EsPromedioMinimo && c.Tipo != TipoDeCondicion.Numero))
            return null;

        var resultados = condiciones.Select(c =>
        {
            var valor = c.EsPromedioMinimo ? new ValorAcademico(Numero: promedio) : valores.GetValueOrDefault(c.Nombre);
            return new ResultadoDeCondicion(c, valor, Cumple(c, valor));
        }).ToArray();

        var incumplidas = resultados.Where(r => !r.Cumple).ToArray();
        var consecuencia = incumplidas.Select(r => r.Condicion.Consecuencia).Max();
        var evaluacion = new EvaluacionAcademicaVigente(beca.Id, periodoAcademicoId, incumplidas.Length == 0, promedio,
            hayConsecuenciaPendiente || consecuencia is ConsecuenciaDePermanencia.Suspension or ConsecuenciaDePermanencia.Revocacion);
        return new ResultadoDePermanencia(evaluacion, resultados, consecuencia);
    }

    private static bool Cumple(ReglaDePermanencia regla, ValorAcademico? valor)
    {
        return regla.Tipo switch
        {
            TipoDeCondicion.Numero when valor?.Numero is decimal numero =>
                (!regla.Minimo.HasValue || numero >= regla.Minimo) && (!regla.Maximo.HasValue || numero <= regla.Maximo),
            TipoDeCondicion.SiNo when valor?.SiNo is bool afirmativo => afirmativo,
            TipoDeCondicion.Archivo when !string.IsNullOrWhiteSpace(valor?.Archivo) => true,
            TipoDeCondicion.Texto when !string.IsNullOrWhiteSpace(valor?.Texto) => true,
            _ => !regla.Obligatoria && !regla.EsPromedioMinimo && valor is null,
        };
    }
}

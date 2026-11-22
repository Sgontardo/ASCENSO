namespace Ascenso.Evaluacion.Domain.Comun;

/// <summary>
/// Puntaje sobre 100 de un evaluador (HU-18) o consolidado de una postulación (HU-20): entre 0 y 100, redondeado
/// a 2 decimales con <see cref="MidpointRounding.AwayFromZero"/> (decisión 13 de 18).
/// </summary>
public sealed record Puntaje
{
    public static readonly Error Invalido = new("Puntaje.Invalido", "El puntaje debe estar entre 0 y 100.");

    private Puntaje(decimal valor) => Valor = valor;

    public decimal Valor { get; }

    public static Result<Puntaje> Crear(decimal valor)
    {
        var redondeado = decimal.Round(valor, 2, MidpointRounding.AwayFromZero);
        return redondeado is >= 0m and <= 100m ? new Puntaje(redondeado) : Invalido;
    }

    /// <summary>Promedio simple de los puntajes Enviados, redondeado a 2 decimales AwayFromZero (HU-20 CA-20.1, decisión 13).</summary>
    public static Puntaje Promedio(IReadOnlyCollection<Puntaje> puntajes)
    {
        if (puntajes.Count == 0)
            throw new ArgumentException("Se requiere al menos un puntaje para calcular el promedio.", nameof(puntajes));

        var promedio = decimal.Round(puntajes.Average(p => p.Valor), 2, MidpointRounding.AwayFromZero);
        return new Puntaje(promedio);
    }

    public override string ToString() => Valor.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture);
}

using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Ciclos;

// Value Objects de la rúbrica (11-value-objects). Inmutables, comparados por valor y válidos por construcción:
// solo se obtienen con Crear, que devuelve un Result (D-A2-02).

/// <summary>Porcentaje de un criterio dentro de la rúbrica: mayor que 0 y hasta 100, con hasta 2 decimales (RD-43).</summary>
public sealed record Peso
{
    private Peso(decimal valor) => Valor = valor;

    public decimal Valor { get; }

    public static Result<Peso> Crear(decimal valor) =>
        valor > 0m && valor <= 100m && Decimales.HastaDos(valor)
            ? new Peso(valor)
            : RubricaErrors.PesoInvalido;
}

/// <summary>Mínimo y máximo de la nota de un criterio: mínimo ≥ 0 y máximo > mínimo (CA-15.3, FA-2).</summary>
public sealed record RangoDePuntuacion
{
    private RangoDePuntuacion(decimal minimo, decimal maximo)
    {
        Minimo = minimo;
        Maximo = maximo;
    }

    public decimal Minimo { get; }
    public decimal Maximo { get; }

    public static Result<RangoDePuntuacion> Crear(decimal minimo, decimal maximo) =>
        minimo >= 0m && maximo > minimo && Decimales.HastaDos(minimo) && Decimales.HastaDos(maximo)
            ? new RangoDePuntuacion(minimo, maximo)
            : RubricaErrors.RangoInvalido;

    /// <summary>La nota está dentro del rango (HU-18).</summary>
    public bool Contiene(decimal nota) => nota >= Minimo && nota <= Maximo;
}

/// <summary>Diferencia máxima tolerada, en puntos sobre 100, entre puntajes de evaluador: entre 0 y 100.</summary>
public sealed record UmbralDeDiscrepancia
{
    private UmbralDeDiscrepancia(decimal puntos) => Puntos = puntos;

    public decimal Puntos { get; }

    public static Result<UmbralDeDiscrepancia> Crear(decimal puntos) =>
        puntos >= 0m && puntos <= 100m && Decimales.HastaDos(puntos)
            ? new UmbralDeDiscrepancia(puntos)
            : RubricaErrors.UmbralInvalido;

    /// <summary>Hay discrepancia cuando la diferencia supera estrictamente el umbral (CA-21.2).</summary>
    public bool EsSuperadoPor(decimal diferencia) => diferencia > Puntos;
}

/// <summary>Opcional. Debajo de él la postulación no entra en la lista de espera (RD-08): entre 0 y 100.</summary>
public sealed record PuntajeMinimoDeAprobacion
{
    private PuntajeMinimoDeAprobacion(decimal valor) => Valor = valor;

    public decimal Valor { get; }

    public static Result<PuntajeMinimoDeAprobacion> Crear(decimal valor) =>
        valor >= 0m && valor <= 100m && Decimales.HastaDos(valor)
            ? new PuntajeMinimoDeAprobacion(valor)
            : RubricaErrors.PuntajeMinimoInvalido;

    /// <summary>La postulación aprueba si su puntaje consolidado es mayor o igual al mínimo (RD-08, RD-82).</summary>
    public bool Aprueba(Puntaje puntaje) => puntaje.Valor >= Valor;
}

internal static class Decimales
{
    /// <summary>RD-43: el valor no tiene más de 2 decimales significativos (40.00 sí; 33.333 no).</summary>
    public static bool HastaDos(decimal valor) => decimal.Round(valor, 2) == valor;
}

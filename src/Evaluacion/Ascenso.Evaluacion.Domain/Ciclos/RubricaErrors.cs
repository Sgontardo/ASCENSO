using System.Globalization;
using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Ciclos;

/// <summary>Errores esperados del negocio de la rúbrica del ciclo (HU-15, D-A2-02).</summary>
public static class RubricaErrors
{
    public const string CodigoPesoInvalido = "Rubrica.PesoInvalido";
    public const string CodigoRangoInvalido = "Rubrica.RangoInvalido";
    public const string CodigoUmbralInvalido = "Rubrica.UmbralInvalido";
    public const string CodigoPuntajeMinimoInvalido = "Rubrica.PuntajeMinimoInvalido";
    public const string CodigoPesosNoSumanCien = "Rubrica.PesosNoSumanCien";
    public const string CodigoCriterioIncompleto = "Rubrica.CriterioIncompleto";
    public const string CodigoCriterioRepetido = "Rubrica.CriterioRepetido";
    public const string CodigoCongelada = "Rubrica.Congelada";

    public static readonly Error PesoInvalido = new(
        CodigoPesoInvalido,
        "El peso debe ser mayor que 0 y como máximo 100, con hasta 2 decimales.");

    public static readonly Error RangoInvalido = new(
        CodigoRangoInvalido,
        "El rango es inválido: el mínimo no puede ser negativo, el máximo debe ser mayor que el mínimo " +
        "y ambos admiten hasta 2 decimales.");

    public static readonly Error UmbralInvalido = new(
        CodigoUmbralInvalido,
        "El umbral de discrepancia debe estar entre 0 y 100, con hasta 2 decimales.");

    public static readonly Error PuntajeMinimoInvalido = new(
        CodigoPuntajeMinimoInvalido,
        "El puntaje mínimo de aprobación debe estar entre 0 y 100, con hasta 2 decimales.");

    /// <summary>HU-15 FA-4, RN-06b.</summary>
    public static readonly Error Congelada = new(
        CodigoCongelada,
        "La rúbrica está congelada porque la evaluación del ciclo ya comenzó.");

    /// <summary>HU-15 FA-1, RN-06a: "La suma de los pesos debe ser exactamente 100%. Suma actual: {X}%".</summary>
    public static Error PesosNoSumanCien(decimal suma) => new(
        CodigoPesosNoSumanCien,
        $"La suma de los pesos debe ser exactamente 100%. Suma actual: {Formatear(suma)}%");

    /// <summary>RD-42: nombre y descripción obligatorios.</summary>
    public static Error CriterioIncompleto(int posicion) => new(
        CodigoCriterioIncompleto,
        $"El criterio {posicion} debe tener nombre y descripción para el evaluador.");

    /// <summary>RD-42: nombres únicos sin distinguir mayúsculas ni espacios de los extremos.</summary>
    public static Error CriterioRepetido(string nombre) => new(
        CodigoCriterioRepetido,
        $"El criterio «{nombre.Trim()}» está repetido: cada criterio debe tener un nombre distinto.");

    /// <summary>Señala el criterio afectado (HU-15 FA-2) conservando el código del error original.</summary>
    public static Error EnCriterio(string nombre, Error error) =>
        new(error.Codigo, $"Criterio «{nombre.Trim()}»: {error.Descripcion}");

    /// <summary>Número sin ceros sobrantes y con punto decimal: 95, 99.5, 33.33.</summary>
    internal static string Formatear(decimal valor) =>
        valor.ToString("0.##", CultureInfo.InvariantCulture);
}

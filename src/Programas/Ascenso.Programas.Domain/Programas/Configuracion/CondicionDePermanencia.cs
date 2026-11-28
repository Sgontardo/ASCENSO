using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>Tipo de dato con el que se evalúa una condición de permanencia (HU-27 paso 4).</summary>
public enum TipoDeDato
{
    Numero = 1,
    SiNo = 2,
    Archivo = 3,
    Texto = 4
}

/// <summary>Consecuencia por incumplir una condición de permanencia (RF-25).</summary>
public enum Consecuencia
{
    LlamadoDeAtencion = 1,
    Suspension = 2,
    Revocacion = 3
}

/// <summary>
/// Value Object: lo que el becario debe cumplir para conservar la beca (HU-27 paso 4).
/// Valida solo formato; la consecuencia y el límite se exigen al enviar a aprobación
/// (<see cref="VerificadorDeCompletitud"/>). Es el VO que consume el Área 5 (D-A3-05).
/// </summary>
public sealed record CondicionDePermanencia
{
    public const decimal EscalaMinima = 0m;
    public const decimal EscalaMaxima = 20m;

    public string Nombre { get; }
    public TipoDeDato TipoDeDato { get; }
    public decimal? Minimo { get; }
    public decimal? Maximo { get; }
    public bool Obligatoria { get; }
    public Consecuencia? Consecuencia { get; }

    /// <summary>Marca la condición base del programa: el promedio mínimo.</summary>
    public bool EsPromedioMinimo { get; }

    public bool TieneConsecuencia => Consecuencia is not null;
    public bool TieneLimite => Minimo is not null || Maximo is not null;

    private CondicionDePermanencia(string nombre, TipoDeDato tipo, decimal? minimo, decimal? maximo,
        bool obligatoria, Consecuencia? consecuencia, bool esPromedioMinimo)
    {
        Nombre = nombre;
        TipoDeDato = tipo;
        Minimo = minimo;
        Maximo = maximo;
        Obligatoria = obligatoria;
        Consecuencia = consecuencia;
        EsPromedioMinimo = esPromedioMinimo;
    }

    public static Result<CondicionDePermanencia> Crear(
        string? nombre, TipoDeDato tipo, decimal? minimo, decimal? maximo,
        bool obligatoria, Consecuencia? consecuencia, bool esPromedioMinimo)
    {
        var limpio = nombre?.Trim() ?? string.Empty;
        if (limpio.Length is < 3 or > 100)
            return Result.Failure<CondicionDePermanencia>(ConfiguracionErrors.NombreDeCondicionInvalido);

        if (tipo != TipoDeDato.Numero && (minimo is not null || maximo is not null))
            return Result.Failure<CondicionDePermanencia>(ConfiguracionErrors.LimitesSoloParaNumeros);

        if (minimo is not null && maximo is not null && minimo > maximo)
            return Result.Failure<CondicionDePermanencia>(ConfiguracionErrors.LimitesInconsistentes);

        if (esPromedioMinimo &&
            (tipo != TipoDeDato.Numero || minimo is < EscalaMinima or > EscalaMaxima))
            return Result.Failure<CondicionDePermanencia>(ConfiguracionErrors.CondicionBaseInvalida);

        return Result.Success(new CondicionDePermanencia(
            limpio, tipo, minimo, maximo, obligatoria, consecuencia, esPromedioMinimo));
    }

    internal bool MismoNombreQue(CondicionDePermanencia otra)
        => string.Equals(Nombre, otra.Nombre, StringComparison.CurrentCultureIgnoreCase);
}

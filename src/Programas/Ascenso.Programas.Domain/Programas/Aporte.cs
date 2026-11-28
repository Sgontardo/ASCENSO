using Ascenso.Programas.Domain.Shared;

namespace Ascenso.Programas.Domain.Programas;

/// <summary>
/// Datos de un aporte nuevo, antes de validarlo. En los aportes iniciales del registro (HU-26) el periodo,
/// la fecha y la referencia pueden venir vacíos: el programa los completa (design HU-29, decisión 2).
/// En <see cref="ProgramaDeBeca.RegistrarAporte"/> (HU-29) son obligatorios.
/// </summary>
public sealed record NuevoAporte(
    Guid DonanteId,
    Dinero Monto,
    Guid? PeriodoAcademicoId = null,
    DateTimeOffset? FechaDelAporte = null,
    string? ReferenciaDelAcuerdo = null);

/// <summary>
/// Entidad hija inmutable de <see cref="ProgramaDeBeca"/>: monto que un donante entrega a un programa para un
/// periodo académico (RF-13, RD-10). No expone setters ni métodos de cambio o borrado; se corrige con un
/// <see cref="AjusteDeAporte"/> (HU-29 FA-4).
/// </summary>
public sealed class Aporte
{
    public const string ReferenciaDelRegistroInicial = "Aporte inicial al registrar el programa (HU-26)";
    public const int LargoMaximoDeReferencia = 200;

    public Guid Id { get; }
    public Guid ProgramaId { get; }
    public Guid DonanteId { get; }
    public Dinero Monto { get; }
    public Guid PeriodoAcademicoId { get; }
    public DateTimeOffset FechaDelAporte { get; }
    public string ReferenciaDelAcuerdo { get; }
    public DateTimeOffset FechaRegistro { get; }
    public Guid RegistradoPor { get; }

    private Aporte(Guid id, Guid programaId, Guid donanteId, Dinero monto, Guid periodoAcademicoId,
        DateTimeOffset fechaDelAporte, string referenciaDelAcuerdo, DateTimeOffset fechaRegistro, Guid registradoPor)
    {
        Id = id;
        ProgramaId = programaId;
        DonanteId = donanteId;
        Monto = monto;
        PeriodoAcademicoId = periodoAcademicoId;
        FechaDelAporte = fechaDelAporte;
        ReferenciaDelAcuerdo = referenciaDelAcuerdo;
        FechaRegistro = fechaRegistro;
        RegistradoPor = registradoPor;
    }

    /// <summary>
    /// Crea un aporte válido: monto &gt; 0 (FA-3), periodo, fecha no futura y referencia de 1 a 200 caracteres.
    /// </summary>
    internal static Result<Aporte> Crear(Guid programaId, NuevoAporte datos, Guid registradoPor, DateTimeOffset ahora)
    {
        if (datos.Monto.Valor <= 0)
            return Result.Failure<Aporte>(AporteErrors.MontoInvalido);

        if (datos.PeriodoAcademicoId is not { } periodo || periodo == Guid.Empty)
            return Result.Failure<Aporte>(AporteErrors.PeriodoRequerido);

        if (datos.FechaDelAporte is not { } fecha)
            return Result.Failure<Aporte>(AporteErrors.FechaRequerida);

        if (fecha > ahora)
            return Result.Failure<Aporte>(AporteErrors.FechaFutura);

        var referencia = datos.ReferenciaDelAcuerdo?.Trim() ?? string.Empty;
        if (referencia.Length is 0 or > LargoMaximoDeReferencia)
            return Result.Failure<Aporte>(AporteErrors.ReferenciaInvalida);

        return Result.Success(new Aporte(Guid.NewGuid(), programaId, datos.DonanteId, datos.Monto, periodo,
            fecha, referencia, ahora, registradoPor));
    }
}

/// <summary>
/// Entidad hija inmutable de <see cref="ProgramaDeBeca"/>: corrección de un aporte con un registro nuevo,
/// positivo o negativo, con justificación (HU-29 FA-4, RD-10).
/// </summary>
public sealed class AjusteDeAporte
{
    public Guid Id { get; }
    public Guid ProgramaId { get; }
    public Guid AporteOriginalId { get; }
    public MontoDeAjuste Monto { get; }
    public Justificacion Justificacion { get; }
    public DateTimeOffset RegistradoEn { get; }
    public Guid RegistradoPor { get; }

    private AjusteDeAporte(Guid id, Guid programaId, Guid aporteOriginalId, MontoDeAjuste monto,
        Justificacion justificacion, DateTimeOffset registradoEn, Guid registradoPor)
    {
        Id = id;
        ProgramaId = programaId;
        AporteOriginalId = aporteOriginalId;
        Monto = monto;
        Justificacion = justificacion;
        RegistradoEn = registradoEn;
        RegistradoPor = registradoPor;
    }

    internal static AjusteDeAporte Crear(Guid programaId, Guid aporteOriginalId, MontoDeAjuste monto,
        Justificacion justificacion, Guid registradoPor, DateTimeOffset ahora)
        => new(Guid.NewGuid(), programaId, aporteOriginalId, monto, justificacion, ahora, registradoPor);
}

/// <summary>Value Object: monto de un ajuste, positivo o negativo, distinto de cero, con 2 decimales como máximo.</summary>
public sealed record MontoDeAjuste
{
    public decimal Valor { get; }

    private MontoDeAjuste(decimal valor) => Valor = valor;

    public static Result<MontoDeAjuste> Crear(decimal valor)
        => valor == 0m || decimal.Round(valor, 2) != valor
            ? Result.Failure<MontoDeAjuste>(AporteErrors.AjusteMontoInvalido)
            : Result.Success(new MontoDeAjuste(valor));

    public override string ToString() => Valor.ToString("F2");
}

/// <summary>Value Object: justificación obligatoria de una corrección (RN-03), de 5 a 1.000 caracteres, recortada.</summary>
public sealed record Justificacion
{
    public string Valor { get; }

    private Justificacion(string valor) => Valor = valor;

    public static Result<Justificacion> Crear(string? texto)
    {
        var limpio = texto?.Trim() ?? string.Empty;
        return limpio.Length is < 5 or > 1_000
            ? Result.Failure<Justificacion>(AporteErrors.JustificacionInvalida)
            : Result.Success(new Justificacion(limpio));
    }

    public override string ToString() => Valor;
}

/// <summary>Errores tipados de aportes y ajustes (HU-29).</summary>
public static class AporteErrors
{
    public static readonly Error MontoInvalido = new("Aporte.MontoInvalido",
        "El monto del aporte debe ser mayor que cero.");

    public static readonly Error PeriodoRequerido = new("Aporte.PeriodoRequerido",
        "El aporte debe indicar el periodo académico.");

    public static readonly Error FechaRequerida = new("Aporte.FechaRequerida",
        "El aporte debe indicar la fecha del aporte.");

    public static readonly Error FechaFutura = new("Aporte.FechaFutura",
        "La fecha del aporte no puede ser futura.");

    public static readonly Error ReferenciaInvalida = new("Aporte.ReferenciaInvalida",
        "La referencia del acuerdo es obligatoria y no puede superar 200 caracteres.");

    public static readonly Error Inexistente = new("Aporte.Inexistente",
        "El aporte que se quiere ajustar no existe en este programa.");

    public static readonly Error NetoNegativo = new("Aporte.NetoNegativo",
        "El ajuste dejaría el aporte con un monto neto negativo: no se puede corregir por más de lo aportado.");

    public static readonly Error AjusteMontoInvalido = new("Ajuste.MontoInvalido",
        "El monto del ajuste debe ser distinto de cero y tener como máximo dos decimales.");

    public static readonly Error JustificacionInvalida = new("Ajuste.JustificacionInvalida",
        "La justificación del ajuste es obligatoria y debe tener entre 5 y 1.000 caracteres.");
}

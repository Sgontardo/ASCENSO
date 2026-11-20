using Ascenso.Evaluacion.Domain.Comun;

namespace Ascenso.Evaluacion.Domain.Evaluaciones;

/// <summary>Motivo de un conflicto de interés declarado por el evaluador (HU-17 FA-1).</summary>
public enum CausaDeConflicto
{
    Parentesco = 1,
    RelacionAcademica = 2,
    RelacionLaboral = 3,
    RelacionPersonal = 4,
    Otra = 5
}

/// <summary>
/// Declaración obligatoria del evaluador, con o sin conflicto de interés, antes de ver el expediente (RN-02, HU-17).
/// Con conflicto exige la causa y una explicación no vacía, para cualquier causa (RD-59).
/// </summary>
public sealed record DeclaracionDeConflicto
{
    private DeclaracionDeConflicto() { } // EF Core

    private DeclaracionDeConflicto(
        bool tieneConflicto, CausaDeConflicto? causa, Justificacion? explicacion, DateTimeOffset declaradaEn)
    {
        TieneConflicto = tieneConflicto;
        Causa = causa;
        Explicacion = explicacion;
        DeclaradaEn = declaradaEn;
    }

    public bool TieneConflicto { get; private set; }
    public CausaDeConflicto? Causa { get; private set; }

    /// <summary>Solo con conflicto. Queda en la bitácora; no viaja en la alerta al Coordinador (RD-61).</summary>
    public Justificacion? Explicacion { get; private set; }

    public DateTimeOffset DeclaradaEn { get; private set; }

    public static DeclaracionDeConflicto SinConflicto(DateTimeOffset declaradaEn) => new(false, null, null, declaradaEn);

    public static DeclaracionDeConflicto ConConflicto(
        CausaDeConflicto causa, Justificacion explicacion, DateTimeOffset declaradaEn) =>
        new(true, causa, explicacion, declaradaEn);
}

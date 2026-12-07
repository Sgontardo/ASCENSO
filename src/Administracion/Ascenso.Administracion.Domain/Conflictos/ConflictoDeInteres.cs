using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Conflictos;

/// <summary>
/// Registro único de un conflicto de interés de un miembro del personal con un postulante (HU-79, RF-39; D-A7-03).
/// <para>Invariantes: I-CI1 irreversible (no hay editar ni retirar) · I-CI2 uno por (declarante, postulante), que
/// garantiza el índice único · I-CI3 ligado a la persona, vigente en todos los ciclos · I-CI4 causa y explicación
/// obligatorias (docs/ddd/area-7/08-agregado-conflicto-de-interes.md).</para>
/// </summary>
public sealed class ConflictoDeInteres : RaizDeAgregado
{
    public const int LongitudMaximaDeExplicacion = 500;

    private ConflictoDeInteres() { } // EF Core

    public ConflictoId Id { get; private set; }
    public UsuarioId DeclaranteId { get; private set; }
    public RolDelPersonal RolDelDeclarante { get; private set; }
    public PersonaId PostulanteId { get; private set; }
    public CausaDeConflicto Causa { get; private set; }
    public string Explicacion { get; private set; } = string.Empty;
    public DateTimeOffset DeclaradoEn { get; private set; }

    /// <summary>Postulación o beca desde la que se declaró, si se conoce.</summary>
    public Guid? OrigenId { get; private set; }

    /// <summary>
    /// Las decisiones de un Coordinador o de la Dirección pasan a un responsable alterno; las de un Miembro del
    /// comité las reasigna Evaluación (HU-17).
    /// </summary>
    public bool RequiereResponsableAlterno => RolDelDeclarante is RolDelPersonal.Coordinador or RolDelPersonal.Direccion;

    /// <summary>Declaración de un Coordinador o de la Dirección (HU-79 pasos 3 a 5).</summary>
    public static Result<ConflictoDeInteres> Declarar(
        UsuarioId declarante, RolDelPersonal rol, PersonaId postulante, CausaDeConflicto causa, string? explicacion,
        Guid? origenId, DateTimeOffset ahora)
    {
        if (rol is not (RolDelPersonal.Coordinador or RolDelPersonal.Direccion))
            return Error.AccesoDenegado;

        var conflicto = Crear(declarante, rol, postulante, causa, explicacion, origenId, ahora);
        if (conflicto.EsExito)
            conflicto.Valor.Registrar(new ConflictoDeInteresDeclarado(
                conflicto.Valor.Id, declarante, rol, postulante, causa, origenId, ahora));
        return conflicto;
    }

    /// <summary>
    /// Incorpora al registro único el conflicto que un Miembro del comité declaró en Evaluación (HU-79 FA-5).
    /// Conserva la fecha en que se declaró allá.
    /// </summary>
    public static Result<ConflictoDeInteres> ConsolidarDelComite(
        UsuarioId evaluador, PersonaId postulante, CausaDeConflicto causa, string? explicacion, Guid? postulacionId,
        DateTimeOffset declaradoEn)
    {
        var conflicto = Crear(evaluador, RolDelPersonal.MiembroDelComite, postulante, causa, explicacion, postulacionId, declaradoEn);
        if (conflicto.EsExito)
            conflicto.Valor.Registrar(new ConflictoDelComiteConsolidado(
                conflicto.Valor.Id, evaluador, postulante, causa, postulacionId, declaradoEn));
        return conflicto;
    }

    private static Result<ConflictoDeInteres> Crear(
        UsuarioId declarante, RolDelPersonal rol, PersonaId postulante, CausaDeConflicto causa, string? explicacion,
        Guid? origenId, DateTimeOffset momento)
    {
        if (postulante.Valor == Guid.Empty)
            return ConflictosErrors.PostulanteRequerido;
        if (!Enum.IsDefined(causa))
            return ConflictosErrors.CausaInvalida;
        var texto = explicacion?.Trim() ?? string.Empty;
        if (texto.Length == 0)
            return ConflictosErrors.ExplicacionRequerida;
        if (texto.Length > LongitudMaximaDeExplicacion)
            return ConflictosErrors.ExplicacionMuyLarga;

        return new ConflictoDeInteres
        {
            Id = ConflictoId.Nuevo(),
            DeclaranteId = declarante,
            RolDelDeclarante = rol,
            PostulanteId = postulante,
            Causa = causa,
            Explicacion = texto,
            DeclaradoEn = momento,
            OrigenId = origenId
        };
    }
}

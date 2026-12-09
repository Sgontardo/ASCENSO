using Ascenso.Administracion.Domain.Usuarios;

namespace Ascenso.Administracion.Domain.Autorizacion;

/// <summary>Quién es la persona para decidir: personal de la Fundación (con tipo) o persona externa (solo lo suyo).</summary>
public enum ClaseDeSujeto
{
    Interno,
    EvaluadorExterno,
    Postulante,
    Becario,
    Desconocido
}

/// <summary>
/// Lo que se sabe de la persona al decidir, leído del modelo en cada operación y nunca solo del token (D-A7-06):
/// estado, permisos de su tipo, alcance, personas con las que declaró conflicto y postulantes que tiene como
/// responsable alterno (docs/ddd/area-7/09-servicio-de-autorizacion.md).
/// </summary>
public sealed record ContextoDeAutorizacion(
    Guid UsuarioId,
    ClaseDeSujeto Clase,
    bool Activo,
    string? Tipo,
    IReadOnlySet<string> Permisos,
    TipoDeAlcance Alcance,
    IReadOnlySet<Guid> Programas,
    IReadOnlySet<Guid> PersonasConConflicto,
    IReadOnlySet<Guid> PostulantesComoAlterno)
{
    public bool EsExterno => Clase is ClaseDeSujeto.Postulante or ClaseDeSujeto.Becario;

    /// <summary>RN-12: todo el personal (interno o evaluador externo) entra con segundo factor.</summary>
    public bool RequiereSegundoFactor => Clase is ClaseDeSujeto.Interno or ClaseDeSujeto.EvaluadorExterno;

    public static ContextoDeAutorizacion SinAcceso(Guid usuarioId) => new(usuarioId, ClaseDeSujeto.Desconocido, false, null,
        new HashSet<string>(), TipoDeAlcance.Programas, new HashSet<Guid>(), new HashSet<Guid>(), new HashSet<Guid>());
}

/// <summary>
/// El dato sobre el que se actúa, si lo hay: su programa, la persona postulante a la que se refiere (para conflictos
/// y alternos) y su dueño (para Postulantes y Becarios).
/// </summary>
public sealed record RecursoProtegido(Guid? ProgramaId = null, Guid? PersonaId = null, Guid? PropietarioId = null);

public enum MotivoDeDenegacion
{
    SegundoFactorRequerido,
    UsuarioInactivo,
    SinPermiso,
    DatoAjeno,
    FueraDeAlcance,
    ConflictoDeInteres
}

/// <summary>
/// Resultado de autorizar. Hacia afuera toda denegación es igual ("No tiene permiso para esta operación", CA-77.4);
/// el motivo solo va a la bitácora. <c>VerDatosSensibles</c> dice si se entregan los datos socioeconómicos y los
/// documentos del expediente (RD-25, CA-77.3).
/// </summary>
public sealed record Decision(bool Permitido, MotivoDeDenegacion? Motivo, bool VerDatosSensibles)
{
    public const string MensajeUniforme = "No tiene permiso para esta operación.";

    public static Decision Permitir(bool verDatosSensibles) => new(true, null, verDatosSensibles);
    public static Decision Denegar(MotivoDeDenegacion motivo) => new(false, motivo, false);
}

/// <summary>
/// Punto único de decisión de acceso (RD-23), en el orden del modelo (Chain of Responsibility): segundo factor,
/// usuario activo, permiso del tipo o propiedad del dato, alcance (o responsable alterno) y conflicto de interés.
/// La sesión válida la comprueba antes la validación del JWT (FA-1).
/// </summary>
public static class ServicioDeAutorizacion
{
    public static Decision Autorizar(ContextoDeAutorizacion contexto, bool sesionConSegundoFactor, string? permiso, RecursoProtegido? recurso)
    {
        recurso ??= new RecursoProtegido();

        if (contexto.RequiereSegundoFactor && !sesionConSegundoFactor)
            return Decision.Denegar(MotivoDeDenegacion.SegundoFactorRequerido);
        if (!contexto.Activo)
            return Decision.Denegar(MotivoDeDenegacion.UsuarioInactivo);

        // Postulantes y Becarios: solo lo propio, sin permisos de tipo (FA-3, CA-77.1).
        if (contexto.EsExterno)
            return recurso.PropietarioId == contexto.UsuarioId
                ? Decision.Permitir(verDatosSensibles: true)
                : Decision.Denegar(MotivoDeDenegacion.DatoAjeno);

        if (permiso is null || !contexto.Permisos.Contains(permiso))
            return Decision.Denegar(MotivoDeDenegacion.SinPermiso);

        var esAlterno = recurso.PersonaId is { } persona && contexto.PostulantesComoAlterno.Contains(persona);
        if (!esAlterno && !EnAlcance(contexto, recurso.ProgramaId))
            return Decision.Denegar(MotivoDeDenegacion.FueraDeAlcance);

        // RN-02: con conflicto declarado, la persona queda fuera de su alcance (FA-5, CA-77.6).
        if (recurso.PersonaId is { } postulante && contexto.PersonasConConflicto.Contains(postulante))
            return Decision.Denegar(MotivoDeDenegacion.ConflictoDeInteres);

        return Decision.Permitir(contexto.Permisos.Contains(Permisos.VerDatosSocioeconomicos));
    }

    private static bool EnAlcance(ContextoDeAutorizacion contexto, Guid? programa) =>
        programa is not { } id || contexto.Alcance == TipoDeAlcance.Todos || contexto.Programas.Contains(id);
}

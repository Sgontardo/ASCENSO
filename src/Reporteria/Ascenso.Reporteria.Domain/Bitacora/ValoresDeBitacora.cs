using Ascenso.Reporteria.Domain.Comun;

namespace Ascenso.Reporteria.Domain.Bitacora;

/// <summary>Quién actúa: una persona usuaria o un proceso programado.</summary>
public enum TipoDeActor
{
    Usuario,
    Sistema
}

/// <summary>
/// Actor de un registro: la persona con su rol en ese momento, o el sistema con el nombre del proceso (CA-70.2).
/// </summary>
public sealed record Actor
{
    public const string RolDelSistema = "Sistema";

    private Actor(TipoDeActor tipo, Guid? usuarioId, string? nombre, string rol)
    {
        Tipo = tipo;
        UsuarioId = usuarioId;
        Nombre = nombre;
        Rol = rol;
    }

    public TipoDeActor Tipo { get; }
    public Guid? UsuarioId { get; }

    /// <summary>Nombre de la persona si se conoce; para el sistema, el nombre del proceso programado.</summary>
    public string? Nombre { get; }

    public string Rol { get; }

    public static Result<Actor> DeUsuario(Guid usuarioId, string rol, string? nombre = null)
    {
        if (usuarioId == Guid.Empty)
            return BitacoraErrors.ActorSinIdentificar;
        if (string.IsNullOrWhiteSpace(rol))
            return BitacoraErrors.ActorSinRol;
        return new Actor(TipoDeActor.Usuario, usuarioId, Recortar(nombre), rol.Trim());
    }

    public static Result<Actor> DelSistema(string nombreDelProceso)
    {
        if (string.IsNullOrWhiteSpace(nombreDelProceso))
            return BitacoraErrors.ProcesoSinNombre;
        return new Actor(TipoDeActor.Sistema, null, nombreDelProceso.Trim(), RolDelSistema);
    }

    /// <summary>Reconstruye un actor ya guardado (sin validar de nuevo).</summary>
    public static Actor Restaurar(TipoDeActor tipo, Guid? usuarioId, string? nombre, string rol) =>
        new(tipo, usuarioId, nombre, rol);

    private static string? Recortar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}

/// <summary>Lo que la decisión afectó: tipo (Postulacion, Beca, Oferta, Desembolso, Usuario…) e identificador.</summary>
public sealed record EntidadAfectada(string Tipo, string Id)
{
    public static Result<EntidadAfectada> Crear(string? tipo, string? id)
    {
        if (string.IsNullOrWhiteSpace(tipo) || string.IsNullOrWhiteSpace(id))
            return BitacoraErrors.EntidadSinIdentificar;
        return new EntidadAfectada(tipo.Trim(), id.Trim());
    }
}

/// <summary>
/// Lo que llega a la bitácora antes de sellarse. <see cref="Datos"/> ya pasó por la
/// <see cref="PoliticaDeEnmascaramiento"/>.
/// </summary>
public sealed record EntradaDeBitacora(
    Guid ClaveDeIdempotencia,
    string Origen,
    DateTimeOffset OcurridoEn,
    Actor Actor,
    string Accion,
    EntidadAfectada Entidad,
    Guid? ProgramaId,
    Guid? PersonaAfectadaId,
    string? EstadoAnterior,
    string? EstadoNuevo,
    string? Justificacion,
    string Datos,
    string Correlacion);

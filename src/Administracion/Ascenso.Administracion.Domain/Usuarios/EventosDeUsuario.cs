using Ascenso.Administracion.Domain.Comun;

namespace Ascenso.Administracion.Domain.Usuarios;

// Eventos de los usuarios internos (docs/ddd/area-7/14-eventos-de-dominio.md). No llevan correo ni nombre: quien
// necesite el contacto lo pide al directorio interno de Administración.

/// <summary>La Dirección creó un usuario interno o un evaluador externo (CA-75.1).</summary>
public sealed record UsuarioInternoCreado(
    UsuarioId UsuarioId, ClaseDeUsuario Clase, string Tipo, TipoDeAlcance Alcance, IReadOnlyList<Guid> Programas,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>Cambió el tipo o el alcance; rige desde la siguiente operación (CA-75.4).</summary>
public sealed record PermisosDeUsuarioCambiados(
    UsuarioId UsuarioId, string TipoAnterior, string TipoNuevo, TipoDeAlcance AlcanceAnterior,
    IReadOnlyList<Guid> ProgramasAnteriores, TipoDeAlcance AlcanceNuevo, IReadOnlyList<Guid> ProgramasNuevos,
    DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>
/// La Dirección desactivó al usuario (FA-4). Evaluación anula sus evaluaciones Asignadas o En borrador y avisa al
/// Coordinador; Comunicaciones anula sus plazos del comité.
/// </summary>
public sealed record UsuarioDesactivado(
    UsuarioId UsuarioId, string Tipo, ClaseDeUsuario Clase, string Motivo, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

/// <summary>El usuario vuelve a estar activo con todo su historial (FA-7).</summary>
public sealed record UsuarioReactivado(UsuarioId UsuarioId, string Tipo, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>El usuario debe vincular de nuevo su aplicación autenticadora (FA-6).</summary>
public sealed record SegundoFactorRestablecido(UsuarioId UsuarioId, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

/// <summary>El usuario abrió una sesión con contraseña y código de su aplicación autenticadora (HU-74, RN-12).</summary>
public sealed record SesionIniciadaConDosPasos(UsuarioId UsuarioId, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IHechoDeLaPersona;

/// <summary>El usuario vinculó su aplicación autenticadora en su primer ingreso o tras un restablecimiento (HU-74 FA-1).</summary>
public sealed record SegundoFactorConfigurado(UsuarioId UsuarioId, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn), IHechoDeLaPersona;

/// <summary>
/// Códigos del segundo factor fallidos hasta bloquear el inicio de sesión (HU-74 FA-2, CA-74.3). Comunicaciones avisa
/// al usuario.
/// </summary>
public sealed record VerificacionEnDosPasosFallida(UsuarioId UsuarioId, int Intentos, DateTimeOffset BloqueadaHasta, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn), IHechoDeLaPersona;

/// <summary>La Dirección creó un tipo de usuario (HU-76 FA-2).</summary>
public sealed record TipoDeUsuarioCreado(string Codigo, string Nombre, IReadOnlyList<string> Permisos, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

/// <summary>
/// Cambiaron los permisos de un tipo, con la lista anterior y la nueva (CA-76.5). Afecta a todos sus usuarios desde
/// su siguiente operación: el servicio de autorización (HU-77) olvida lo que tenía guardado de ellos.
/// </summary>
public sealed record PermisosDeTipoCambiados(
    string Codigo, IReadOnlyList<string> PermisosAnteriores, IReadOnlyList<string> PermisosNuevos, DateTimeOffset OcurridoEn)
    : EventoDeDominio(OcurridoEn);

/// <summary>La Dirección eliminó un tipo sin usuarios activos (HU-76 FA-3).</summary>
public sealed record TipoDeUsuarioEliminado(string Codigo, DateTimeOffset OcurridoEn) : EventoDeDominio(OcurridoEn);

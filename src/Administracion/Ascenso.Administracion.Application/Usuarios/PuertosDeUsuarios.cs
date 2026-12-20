using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;

namespace Ascenso.Administracion.Application.Usuarios;

/// <summary>Usuarios internos (escritura).</summary>
public interface IUsuariosRepository
{
    Task<Usuario?> ObtenerAsync(UsuarioId id, CancellationToken ct = default);
    Task<bool> ExisteCorreoAsync(Correo correo, CancellationToken ct = default);
    void Agregar(Usuario usuario);

    /// <summary>
    /// Toma el candado de las Direcciones dentro de la transacción en curso y cuenta las activas. Dos solicitudes
    /// simultáneas no pueden dejar la plataforma sin Dirección (CA-75.7).
    /// </summary>
    Task<int> BloquearYContarDireccionesActivasAsync(CancellationToken ct = default);
}

/// <summary>Tipos de usuario vigentes (no eliminados) para asignarlos o leer sus permisos (HU-76).</summary>
public interface ICatalogoDeTipos
{
    /// <summary>Para leer: sin candado.</summary>
    Task<TipoDeUsuario?> ObtenerVigenteAsync(string codigo, CancellationToken ct = default);

    /// <summary>
    /// Para asignarlo a un usuario dentro de la transacción en curso: toma el candado compartido del catálogo, así no se
    /// elimina el tipo mientras alguien lo asigna (CA-76.3).
    /// </summary>
    Task<TipoDeUsuario?> ObtenerParaAsignarAsync(string codigo, CancellationToken ct = default);
}

/// <summary>Tipos de usuario (escritura, HU-76).</summary>
public interface ITiposDeUsuarioRepository
{
    /// <summary>Con los eliminados.</summary>
    Task<TipoDeUsuario?> ObtenerAsync(string codigo, CancellationToken ct = default);
    Task<bool> ExisteAsync(string codigo, CancellationToken ct = default);
    void Agregar(TipoDeUsuario tipo);

    /// <summary>Toma el candado exclusivo del catálogo (dentro de la transacción) y cuenta los usuarios activos del tipo.</summary>
    Task<int> BloquearYContarUsuariosActivosAsync(string codigo, CancellationToken ct = default);
}

/// <summary>Lado de lectura de los tipos (CQRS).</summary>
public interface ILecturaDeTipos
{
    Task<IReadOnlyList<TipoDeUsuarioDto>> ListarAsync(CancellationToken ct = default);
    Task<TipoDeUsuarioDto?> ObtenerAsync(string codigo, CancellationToken ct = default);
    Task<int> ContarUsuariosActivosAsync(string codigo, CancellationToken ct = default);
}

public sealed record TipoDeUsuarioDto(
    string Codigo, string Nombre, bool EsBase, bool RequiereSegundoFactor, IReadOnlyList<string> Permisos, int UsuariosActivos);

/// <summary>Lo que pasará si se confirma el cambio de permisos (HU-76 paso 4).</summary>
public sealed record VistaPreviaDePermisosDto(
    string Codigo, int UsuariosAfectados, IReadOnlyList<string> Agregados, IReadOnlyList<string> Quitados);

/// <summary>Lista fija de operaciones y pares incompatibles, para armar la pantalla de Tipos de usuario.</summary>
public sealed record CatalogoDePermisosDto(IReadOnlyList<string> Permisos, IReadOnlyList<ParIncompatibleDto> Incompatibles);

public sealed record ParIncompatibleDto(string A, string B);

/// <summary>Cuenta que ya existe en el proveedor de identidad.</summary>
public sealed record CuentaExistente(UsuarioId Id, IReadOnlyCollection<string> Roles);

/// <summary>
/// Capa anticorrupción sobre Keycloak: la cuenta, la contraseña, el segundo factor y las sesiones viven allá.
/// El rol del realm es el código del tipo de usuario, que es lo que hoy leen los demás servicios en el JWT.
/// Un fallo de comunicación vuelve como error <c>Integracion.*</c> (503) y no se confirma nada.
/// </summary>
public interface IProveedorDeIdentidad
{
    Task<Result<CuentaExistente?>> BuscarPorCorreoAsync(Correo correo, CancellationToken ct = default);

    /// <summary>Crea la cuenta habilitada con el rol del tipo y envía la invitación para fijar contraseña y segundo factor.</summary>
    Task<Result<UsuarioId>> CrearCuentaEInvitarAsync(Correo correo, string nombre, string rol, CancellationToken ct = default);

    Task<Result> CambiarRolAsync(UsuarioId id, string rolAnterior, string rolNuevo, CancellationToken ct = default);

    /// <summary>Deshabilita la cuenta y cierra todas sus sesiones.</summary>
    Task<Result> DeshabilitarAsync(UsuarioId id, CancellationToken ct = default);

    Task<Result> HabilitarAsync(UsuarioId id, CancellationToken ct = default);

    /// <summary>Borra la credencial del autenticador y exige configurarla en el siguiente ingreso.</summary>
    Task<Result> RestablecerSegundoFactorAsync(UsuarioId id, CancellationToken ct = default);

    /// <summary>
    /// HU-73: cuenta de postulante con su contraseña, el correo sin verificar y el rol Postulante. Una contraseña que no
    /// cumple la política del realm vuelve como <c>Validacion.ContrasenaDebil</c> y un correo ya usado como
    /// <c>Cuentas.CorreoNoDisponible</c>.
    /// </summary>
    Task<Result<UsuarioId>> CrearCuentaDePostulanteAsync(Correo correo, string nombre, string contrasena, CancellationToken ct = default);

    /// <summary>Envía el enlace de verificación del correo, que vence a las 24 horas (FA-3).</summary>
    Task<Result> EnviarVerificacionAsync(UsuarioId id, CancellationToken ct = default);

    /// <summary>Envía el enlace para definir una contraseña nueva (FA-5).</summary>
    Task<Result> EnviarRecuperacionAsync(UsuarioId id, CancellationToken ct = default);

    /// <summary>Agrega un rol del realm a la cuenta; si ya lo tiene, no pasa nada (CA-73.5).</summary>
    Task<Result> AgregarRolAsync(UsuarioId id, string rol, CancellationToken ct = default);

    /// <summary>Guarda un atributo de usuario en el proveedor de identidad preservando los atributos existentes.</summary>
    Task<Result> EstablecerAtributoAsync(UsuarioId id, string nombre, string valor, CancellationToken ct = default);
}

/// <summary>Lado de lectura (CQRS).</summary>
public interface ILecturaDeUsuarios
{
    Task<IReadOnlyList<UsuarioDto>> ListarAsync(EstadoDeUsuario? estado, string? tipo, CancellationToken ct = default);
    Task<UsuarioDto?> ObtenerAsync(UsuarioId id, CancellationToken ct = default);
    Task<ContactoDelUsuarioDto?> ObtenerContactoAsync(UsuarioId id, CancellationToken ct = default);
}

public sealed record UsuarioDto(
    Guid Id, string Correo, string Nombre, ClaseDeUsuario Clase, string Tipo, TipoDeAlcance Alcance,
    IReadOnlyList<Guid> Programas, string? Institucion, EstadoDeUsuario Estado, DateTimeOffset CreadoEn,
    DateTimeOffset? DesactivadoEn, string? MotivoDeDesactivacion);

/// <summary>
/// Lo que puede hacer el usuario ahora mismo: estado, tipo, permisos y alcance. Es lo que consultará el servicio de
/// autorización de la HU-77 en cada operación, así que un cambio rige desde la siguiente (CA-75.4).
/// </summary>
public sealed record PermisosDelUsuarioDto(
    Guid UsuarioId, bool Activo, ClaseDeUsuario Clase, string Tipo, IReadOnlyCollection<string> Permisos,
    TipoDeAlcance Alcance, IReadOnlyList<Guid> Programas);

/// <summary>Contacto para los demás servicios (Comunicaciones): sin datos de permisos.</summary>
public sealed record ContactoDelUsuarioDto(Guid UsuarioId, string Nombre, string Correo, bool Activo, string Tipo);

/// <summary>Errores de integración con el proveedor de identidad.</summary>
public static class ErroresDeIdentidad
{
    public static readonly Error ProveedorNoDisponible = new("Integracion.ProveedorDeIdentidadNoDisponible",
        "No se pudo completar la operación en el proveedor de identidad; inténtelo más tarde.");

    public static readonly Error CorreoNoEnviado = new("Integracion.CorreoDeIdentidadNoEnviado",
        "No se pudo enviar el correo con el enlace; inténtelo más tarde.");
}

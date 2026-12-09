using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Cuentas;

namespace Ascenso.Administracion.Application.Cuentas;

/// <summary>Cuentas de postulantes y becarios (escritura, HU-73).</summary>
public interface ICuentasRepository
{
    Task<Cuenta?> ObtenerAsync(UsuarioId id, CancellationToken ct = default);
    void Agregar(Cuenta cuenta);
}

/// <summary>
/// Lo que pasó en Keycloak (verificaciones, bloqueos, contraseñas, segundo factor) leído de sus eventos de usuario.
/// <c>Clave</c> identifica el evento para no traducirlo dos veces.
/// </summary>
public sealed record EventoDeIdentidad(
    string Clave, string Tipo, UsuarioId UsuarioId, DateTimeOffset Instante, string? Error, IReadOnlyDictionary<string, string> Detalles)
{
    public string? Detalle(string nombre) => Detalles.TryGetValue(nombre, out var valor) ? valor : null;
}

/// <summary>Fuente de los eventos de Keycloak (puerto de entrada que se consulta cada minuto).</summary>
public interface IFuenteDeEventosDeIdentidad
{
    /// <summary>Los eventos desde ese instante (incluido), del más antiguo al más reciente.</summary>
    Task<Result<IReadOnlyList<EventoDeIdentidad>>> LeerDesdeAsync(DateTimeOffset desde, CancellationToken ct = default);
}

/// <summary>Qué eventos de Keycloak ya se tradujeron y desde cuándo volver a leer.</summary>
public interface IRegistroDeEventosDeIdentidad
{
    Task<DateTimeOffset?> UltimoInstanteAsync(CancellationToken ct = default);
    Task<IReadOnlySet<string>> ProcesadosDesdeAsync(DateTimeOffset desde, CancellationToken ct = default);
    void MarcarProcesado(EventoDeIdentidad evento);
}

/// <summary>Intentos fallidos con los que Keycloak bloquea la cuenta (los mismos del realm, 5 por defecto).</summary>
public sealed record PoliticaDeBloqueo(int Intentos)
{
    public const string Clave = "Cuentas:IntentosAntesDelBloqueo";
}

public sealed record CuentaCreadaDto(Guid Id, string Estado, IReadOnlyList<string> Roles, bool CorreoDeVerificacionEnviado, string Mensaje);

/// <summary>Tipos de evento de Keycloak que traduce Administración.</summary>
public static class EventosDeKeycloak
{
    public const string Inicio = "LOGIN";
    public const string ErrorDeInicio = "LOGIN_ERROR";
    public const string CorreoVerificado = "VERIFY_EMAIL";

    /// <summary>Acción pedida por correo (<c>execute-actions-email</c>) completada; el detalle <c>custom_required_action</c> dice cuál.</summary>
    public const string AccionRequerida = "CUSTOM_REQUIRED_ACTION";
    public const string ContrasenaActualizada = "UPDATE_PASSWORD";
    public const string CredencialActualizada = "UPDATE_CREDENTIAL";
    public const string SegundoFactorActualizado = "UPDATE_TOTP";
    public const string BloqueoTemporal = "USER_DISABLED_BY_TEMPORARY_LOCKOUT";
}

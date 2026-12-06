using Ascenso.Desembolsos.Application.DatosDePago;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;

namespace Ascenso.Desembolsos.Application.Abstracciones;

public static class RolesDeAscenso
{
    public const string Becario = "Becario";
    public const string AdministradorFinanciero = "AdministradorFinanciero";
}

public interface IDatosDePagoRepository
{
    Task<DatosDePagoDelBecario?> ObtenerPorBecarioAsync(BecarioId becarioId, CancellationToken ct);
    Task<DatosDePagoDelBecario?> ObtenerParaActualizarAsync(BecarioId becarioId, CancellationToken ct);
    Task<bool> ExisteParaBecarioAsync(BecarioId becarioId, CancellationToken ct);
    Task AgregarAsync(DatosDePagoDelBecario datos, CancellationToken ct);
    Task ActualizarAsync(DatosDePagoDelBecario datos, CancellationToken ct);
}

/// <summary>Lado de lectura (CQRS): proyecta directo al DTO enmascarado, sin cargar el agregado ni descifrar el número.</summary>
public interface IDatosDePagoQueries
{
    Task<DatosDePagoDto?> ObtenerMisDatosAsync(BecarioId becarioId, CancellationToken ct);
    Task<HistorialDatosDePagoDto?> ObtenerHistorialAsync(BecarioId becarioId, CancellationToken ct);
}

public sealed record EmisionDeOtp(DateTimeOffset VenceEn);

public interface IServicioOtp
{
    Task<Result<EmisionDeOtp>> EmitirAsync(
        Guid actorId, string proposito, string huella, CancellationToken ct);

    Task<Result<ComprobanteOtp>> ValidarAsync(
        Guid actorId, string proposito, string huella, string codigo, CancellationToken ct);
}

/// <summary>
/// Escribe eventos de seguridad (código enviado / verificación fallida) en su propia transacción
/// para que persistan incluso si el comando de negocio revierte.
/// </summary>
public interface IRegistroDeSeguridad
{
    Task RegistrarCodigoEnviadoAsync(
        BecarioId becarioId, UsuarioId actorId, string actorRol, string proposito, CancellationToken ct);

    Task RegistrarVerificacionFallidaAsync(
        BecarioId becarioId, UsuarioId actorId, string actorRol, string motivo, CancellationToken ct);
}

/// <summary>Estados de la beca que interesan a Desembolsos (el dueño del estado es Seguimiento, Área 5).</summary>
public enum EstadoDeLaBeca
{
    Otorgada = 1,
    Activa,
    Renovada,
    Suspendida,
    Concluida,
    Revocada
}

public sealed record InformacionDeBeca(BecarioId BecarioId, EstadoDeLaBeca Estado)
{
    public bool PermiteRegistrarDatosDePago =>
        Estado is EstadoDeLaBeca.Otorgada or EstadoDeLaBeca.Activa;
}

/// <summary>ACL hacia Seguimiento. Devuelve null si la beca no existe.</summary>
public interface IConsultaEstadoBeca
{
    Task<InformacionDeBeca?> ObtenerAsync(BecaId becaId, CancellationToken ct);

    /// <summary>
    /// HU-43: lectura síncrona del estado de la beca justo antes de confirmar un pago (RD-13). Con tiempo de espera
    /// corto y sin reintentos; si no se puede verificar devuelve fallo (fail-closed), nunca un estado supuesto.
    /// La implementación por defecto falla cerrado; los adaptadores de Seguimiento la sustituyen (tarea 3.3).
    /// </summary>
    Task<Result<EstadoBecaParaPagos>> EstadoParaPagosAsync(BecaId becaId, CancellationToken ct) =>
        Task.FromResult(Result.Fallo<EstadoBecaParaPagos>(CalendarioErrors.EstadoDeBecaNoVerificable));
}

public interface IReglasDeCuentaPorBanco
{
    Task<ReglaDeCuenta?> ObtenerAsync(string banco, CancellationToken ct);
}

public interface IProtectorDeDatos
{
    string Proteger(string textoPlano);
    string Desproteger(string textoCifrado);
}

public interface IUnidadDeTrabajo
{
    Task IniciarTransaccionAsync(CancellationToken ct);
    /// <summary>Recoge los eventos, escribe bitácora y outbox, guarda y hace commit.</summary>
    Task ConfirmarAsync(CancellationToken ct);
    Task RevertirAsync(CancellationToken ct);
}

public interface IUsuarioActual
{
    UsuarioId UsuarioId { get; }
    string Rol { get; }
    /// <summary>Solo presente cuando el usuario es un becario.</summary>
    BecarioId? BecarioId { get; }
    string Identificacion { get; }
    bool Tiene2FA { get; }
    bool TieneRol(string rol);
}

public interface IReloj
{
    /// <summary>UTC, recortado a microsegundos para coincidir con timestamptz de PostgreSQL.</summary>
    DateTimeOffset Ahora { get; }
}

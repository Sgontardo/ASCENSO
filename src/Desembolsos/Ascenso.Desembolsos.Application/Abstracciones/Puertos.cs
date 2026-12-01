using Ascenso.Desembolsos.Application.DatosDePago;
using Ascenso.Desembolsos.Domain.Comun;
using Ascenso.Desembolsos.Domain.DatosDePago;

namespace Ascenso.Desembolsos.Application.Abstracciones;

public interface IDatosDePagoRepository
{
    Task<DatosDePagoDelBecario?> ObtenerPorBecarioAsync(BecarioId becarioId, CancellationToken ct);
    Task<bool> ExisteParaBecarioAsync(BecarioId becarioId, CancellationToken ct);
    Task AgregarAsync(DatosDePagoDelBecario datos, CancellationToken ct);
}

/// <summary>Lado de lectura (CQRS): proyecta directo al DTO enmascarado, sin cargar el agregado ni descifrar el número.</summary>
public interface IDatosDePagoQueries
{
    Task<DatosDePagoDto?> ObtenerMisDatosAsync(BecarioId becarioId, CancellationToken ct);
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
}

public interface IReloj
{
    /// <summary>UTC, recortado a microsegundos para coincidir con timestamptz de PostgreSQL.</summary>
    DateTimeOffset Ahora { get; }
}

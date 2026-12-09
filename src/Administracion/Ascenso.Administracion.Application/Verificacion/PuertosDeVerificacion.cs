using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Verificacion;

namespace Ascenso.Administracion.Application.Verificacion;

public interface ICodigosDeVerificacionRepository
{
    /// <summary>El último código emitido para esa persona, operación y huella, si existe.</summary>
    Task<CodigoDeVerificacion?> UltimoAsync(UsuarioId actor, string operacion, string huella, CancellationToken ct = default);

    /// <summary>Códigos aún vigentes para esa persona, operación y huella (se reemplazan al pedir otro).</summary>
    Task<IReadOnlyList<CodigoDeVerificacion>> VigentesAsync(UsuarioId actor, string operacion, string huella, CancellationToken ct = default);

    /// <summary>Cuántos códigos se emitieron a esa persona desde un momento (límite de solicitudes).</summary>
    Task<int> EmitidosDesdeAsync(UsuarioId actor, DateTimeOffset desde, CancellationToken ct = default);

    void Agregar(CodigoDeVerificacion codigo);
}

/// <summary>Correo de la cuenta (Keycloak es la fuente de las cuentas). Ok(null) si la cuenta no tiene correo.</summary>
public interface IDirectorioDeCuentas
{
    Task<Result<string?>> CorreoDeAsync(UsuarioId cuenta, CancellationToken ct = default);
}

/// <summary>Envía el código en claro a la persona. Es el único lugar por donde sale el código.</summary>
public interface IEnvioDeCodigo
{
    Task<Result> EnviarAsync(string correo, string codigo, string operacion, DateTimeOffset venceEn, CancellationToken ct = default);
}

public sealed record CodigoEmitidoDto(DateTimeOffset VenceEn);

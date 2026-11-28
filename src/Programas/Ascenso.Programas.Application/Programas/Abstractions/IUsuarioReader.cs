namespace Ascenso.Programas.Application.Programas.Abstractions;

/// <summary>
/// Puerto de lectura para validar usuarios y roles del sistema (2.1.4).
/// </summary>
public interface IUsuarioReader
{
    Task<bool> EsCoordinadorAsync(Guid usuarioId, CancellationToken ct = default);
}

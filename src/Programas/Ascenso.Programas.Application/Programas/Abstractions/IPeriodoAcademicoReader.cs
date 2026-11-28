namespace Ascenso.Programas.Application.Programas.Abstractions;

/// <summary>
/// Puerto de lectura para verificar existencia de periodos académicos (2.1.2).
/// </summary>
public interface IPeriodoAcademicoReader
{
    Task<bool> ExisteAsync(Guid periodoId, CancellationToken ct = default);
}

using Ascenso.Programas.Domain.Programas;

namespace Ascenso.Programas.Application.Programas.Registrar;

/// <summary>
/// DTO de salida para un aporte persistido en el programa (2.2.2).
/// </summary>
public sealed record AporteRegistradoDto(
    Guid Id,
    Guid DonanteId,
    decimal Monto,
    DateTimeOffset FechaRegistro);

/// <summary>
/// DTO de salida tras registrar un programa de becas (2.2.2).
/// Nunca expone entidades de dominio hacia las capas superiores (proposal.md §4.2).
/// </summary>
public sealed record ProgramaRegistradoDto(
    Guid Id,
    string Nombre,
    string? Descripcion,
    Guid PeriodoInicioId,
    TipoCobertura TipoCobertura,
    int Cupo,
    int DuracionPeriodos,
    bool PermiteAcumulacion,
    bool ExigeCompromiso,
    Guid CoordinadorId,
    EstadoPrograma Estado,
    decimal PresupuestoTotal,
    IReadOnlyList<AporteRegistradoDto> Aportes)
{
    public static ProgramaRegistradoDto Desde(ProgramaDeBeca programa) =>
        new(
            programa.Id,
            programa.Nombre.Valor,
            programa.Descripcion,
            programa.PeriodoInicioId,
            programa.Cobertura.Tipo,
            programa.Cupo.Valor,
            programa.Duracion.Valor,
            programa.PermiteAcumulacion,
            programa.ExigeCompromiso,
            programa.CoordinadorId,
            programa.Estado,
            programa.PresupuestoTotal.Valor,
            programa.Aportes.Select(a => new AporteRegistradoDto(
                a.Id,
                a.DonanteId,
                a.Monto.Valor,
                a.FechaRegistro)).ToList());
}

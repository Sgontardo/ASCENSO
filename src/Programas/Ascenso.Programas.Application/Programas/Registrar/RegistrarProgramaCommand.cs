using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Registrar;

/// <summary>
/// DTO de entrada para la cobertura del programa en la solicitud de registro (2.2.1).
/// </summary>
public sealed record CoberturaDto(
    TipoCobertura Tipo,
    int? Porcentaje = null,
    decimal? MontoFijo = null);

/// <summary>
/// DTO de entrada para cada aporte económico inicial al programa (2.2.1).
/// </summary>
public sealed record AporteDto(
    Guid DonanteId,
    decimal Monto);

/// <summary>
/// Comando de registro de un programa de becas (2.2.1).
/// No incluye presupuestoTotal ni estado (calculados exclusivamente por el servidor - RD-09).
/// </summary>
[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarProgramas)]
public record RegistrarProgramaCommand(
    string Nombre,
    string? Descripcion,
    Guid PeriodoInicioId,
    CoberturaDto Cobertura,
    int Cupo,
    int DuracionPeriodos,
    bool PermiteAcumulacion,
    bool ExigeCompromiso,
    Guid CoordinadorId,
    IReadOnlyList<AporteDto> Aportes) : IRequest<Result<ProgramaRegistradoDto>>, ICommand;

/// <summary>
/// Especialización con el nombre explícito solicitado en los requisitos de HU-26.
/// </summary>
public sealed record RegistrarProgramaDeBecaCommand(
    string Nombre,
    string? Descripcion,
    Guid PeriodoInicioId,
    CoberturaDto Cobertura,
    int Cupo,
    int DuracionPeriodos,
    bool PermiteAcumulacion,
    bool ExigeCompromiso,
    Guid CoordinadorId,
    IReadOnlyList<AporteDto> Aportes) : RegistrarProgramaCommand(
        Nombre, Descripcion, PeriodoInicioId, Cobertura, Cupo, DuracionPeriodos,
        PermiteAcumulacion, ExigeCompromiso, CoordinadorId, Aportes);

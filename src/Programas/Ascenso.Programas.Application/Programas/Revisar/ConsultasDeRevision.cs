using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Programas.Configurar;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Revisar;

// ── DTO de lectura (CQRS): nunca exponen entidades de dominio ──────────────────

public sealed record ProgramaPendienteDto(
    Guid ProgramaId,
    string Nombre,
    Guid CoordinadorId,
    DateTimeOffset? EnviadoAAprobacionEn,
    decimal PresupuestoTotal,
    int VersionDeRevision);

public sealed record AporteDelResumenDto(Guid DonanteId, decimal Monto, DateTimeOffset FechaRegistro);

public sealed record DecisionDeRevisionDto(TipoDeDecision Tipo, Guid DecisorId, DateTimeOffset Fecha, int VersionRevisada, string? Texto);

/// <summary>Resumen completo que la Dirección revisa antes de decidir (spec HU-28, "Resumen completo").</summary>
public sealed record ResumenDeRevisionDto(
    Guid ProgramaId,
    string Nombre,
    string? Descripcion,
    EstadoPrograma Estado,
    TipoCobertura TipoCobertura,
    int? PorcentajeCobertura,
    decimal? MontoFijoPorPeriodo,
    int Cupo,
    int DuracionPeriodos,
    bool PermiteAcumulacion,
    bool ExigeCompromiso,
    Guid CoordinadorId,
    decimal PresupuestoTotal,
    IReadOnlyList<AporteDelResumenDto> Aportes,
    ConfiguracionDelProgramaDto Configuracion,
    int VersionDeRevision,
    DateTimeOffset? EnviadoAAprobacionEn,
    string? UltimasObservaciones,
    IReadOnlyList<DecisionDeRevisionDto> Historial)
{
    public static ResumenDeRevisionDto Desde(ProgramaDeBeca p) => new(
        p.Id,
        p.Nombre.Valor,
        p.Descripcion,
        p.Estado,
        p.Cobertura.Tipo,
        (p.Cobertura as CoberturaParcial)?.Porcentaje,
        (p.Cobertura as CoberturaMontoFijo)?.Monto.Valor,
        p.Cupo.Valor,
        p.Duracion.Valor,
        p.PermiteAcumulacion,
        p.ExigeCompromiso,
        p.CoordinadorId,
        p.PresupuestoTotal.Valor,
        p.Aportes.Select(a => new AporteDelResumenDto(a.DonanteId, a.Monto.Valor, a.FechaRegistro)).ToList(),
        ConfiguracionDelProgramaDto.Desde(p),
        p.VersionDeRevision,
        p.EnviadoAAprobacionEn,
        p.UltimasObservaciones?.Valor,
        p.HistorialDeRevisiones.Select(d => new DecisionDeRevisionDto(d.Tipo, d.DecisorId, d.Fecha, d.VersionRevisada, d.Texto)).ToList());
}

public sealed record PuedePublicarCiclosDto(Guid ProgramaId, EstadoPrograma Estado, bool PuedePublicarCiclos);

// ── Bandeja de pendientes ──────────────────────────────────────────────────────

/// <summary>Bandeja "Programas pendientes de aprobación", del envío más antiguo al más reciente.</summary>
[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.AprobarProgramas)]
public sealed record ObtenerProgramasPendientesDeAprobacionQuery : IRequest<Result<IReadOnlyList<ProgramaPendienteDto>>>;

public sealed class ObtenerProgramasPendientesDeAprobacionHandler
    : IRequestHandler<ObtenerProgramasPendientesDeAprobacionQuery, Result<IReadOnlyList<ProgramaPendienteDto>>>
{
    private readonly IProgramaRepository _programas;

    public ObtenerProgramasPendientesDeAprobacionHandler(IProgramaRepository programas) => _programas = programas;

    public async Task<Result<IReadOnlyList<ProgramaPendienteDto>>> Handle(
        ObtenerProgramasPendientesDeAprobacionQuery query, CancellationToken ct)
    {
        var pendientes = await _programas.ObtenerPendientesDeAprobacionAsync(ct);

        // El puerto ya filtra y ordena; el handler lo garantiza para que la regla no dependa del adaptador.
        IReadOnlyList<ProgramaPendienteDto> bandeja = pendientes
            .Where(p => p.Estado == EstadoPrograma.PendienteDeAprobacion)
            .OrderBy(p => p.EnviadoAAprobacionEn)
            .Select(p => new ProgramaPendienteDto(p.Id, p.Nombre.Valor, p.CoordinadorId, p.EnviadoAAprobacionEn,
                p.PresupuestoTotal.Valor, p.VersionDeRevision))
            .ToList();

        return Result.Success(bandeja);
    }
}

// ── Resumen de revisión ────────────────────────────────────────────────────────

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.AprobarProgramas)]
public sealed record ObtenerResumenDeRevisionQuery(Guid ProgramaId)
    : IRequest<Result<ResumenDeRevisionDto>>, IOperacionDelPrograma;

public sealed class ObtenerResumenDeRevisionHandler : IRequestHandler<ObtenerResumenDeRevisionQuery, Result<ResumenDeRevisionDto>>
{
    private readonly IProgramaRepository _programas;

    public ObtenerResumenDeRevisionHandler(IProgramaRepository programas) => _programas = programas;

    public async Task<Result<ResumenDeRevisionDto>> Handle(ObtenerResumenDeRevisionQuery query, CancellationToken ct)
    {
        var programa = await _programas.ObtenerPorIdAsync(query.ProgramaId, ct);
        return programa is null
            ? Result.Failure<ResumenDeRevisionDto>(ProgramaErrors.NoEncontrado)
            : Result.Success(ResumenDeRevisionDto.Desde(programa));
    }
}

// ── CA-28.4 / FA-3: ¿puede publicar ciclos? (lo consulta la HU-03 del Área 1) ──────

[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador, TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.EmitirOfertas, PermisosDeProgramas.AprobarProgramas)]
public sealed record ConsultarSiPuedePublicarCiclosQuery(Guid ProgramaId)
    : IRequest<Result<PuedePublicarCiclosDto>>, IOperacionDelPrograma;

public sealed class ConsultarSiPuedePublicarCiclosHandler
    : IRequestHandler<ConsultarSiPuedePublicarCiclosQuery, Result<PuedePublicarCiclosDto>>
{
    private readonly IProgramaRepository _programas;

    public ConsultarSiPuedePublicarCiclosHandler(IProgramaRepository programas) => _programas = programas;

    public async Task<Result<PuedePublicarCiclosDto>> Handle(ConsultarSiPuedePublicarCiclosQuery query, CancellationToken ct)
    {
        var programa = await _programas.ObtenerPorIdAsync(query.ProgramaId, ct);
        return programa is null
            ? Result.Failure<PuedePublicarCiclosDto>(ProgramaErrors.NoEncontrado)
            : Result.Success(new PuedePublicarCiclosDto(programa.Id, programa.Estado, programa.PuedePublicarCiclos));
    }
}

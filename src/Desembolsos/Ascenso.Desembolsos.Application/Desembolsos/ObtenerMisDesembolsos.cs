using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>
/// HU-49: consulta del calendario y estado de los desembolsos del Becario autenticado.
/// Sin periodo, devuelve el periodo más reciente del Becario.
/// </summary>
public sealed record ObtenerMisDesembolsos(string? Periodo = null) : IConsulta<MisDesembolsosDto>;

public sealed record MiDesembolsoDto(
    Guid DesembolsoId,
    DateOnly FechaProgramada,
    decimal Monto,
    string Moneda,
    string Destinatario,
    string Estado,
    DateOnly? FechaDePago,
    string? ReferenciaDePago,
    bool RequiereAtencion,
    string? Motivo,
    string? AccionEsperada);

public sealed record SuspensionDeMiBecaDto(
    string Motivo,
    string AccionEsperada,
    DateOnly? FechaDeRevision,
    bool RevisionIndefinida);

public sealed record AccionPendienteDto(string Codigo, string Descripcion);

public sealed record MisDesembolsosDto(
    string Periodo,
    string Moneda,
    decimal MontoAprobado,
    decimal TotalPagado,
    decimal Pendiente,
    string EstadoDeLaBeca,
    bool TieneCalendario,
    string? MensajeSinCalendario,
    IReadOnlyList<MiDesembolsoDto> Desembolsos,
    SuspensionDeMiBecaDto? Suspension,
    IReadOnlyList<AccionPendienteDto> AccionesPendientes,
    IReadOnlyList<string> PeriodosDisponibles);

public sealed class ObtenerMisDesembolsosHandler
    : IRequestHandler<ObtenerMisDesembolsos, Result<MisDesembolsosDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IMisDesembolsosQueries _queries;

    public ObtenerMisDesembolsosHandler(IUsuarioActual usuario, IMisDesembolsosQueries queries)
    {
        _usuario = usuario;
        _queries = queries;
    }

    public async Task<Result<MisDesembolsosDto>> Handle(ObtenerMisDesembolsos consulta, CancellationToken ct)
    {
        if (!_usuario.TieneRol(RolesDeAscenso.Becario) || _usuario.BecarioId is not { } becarioId)
            return Result.Fallo<MisDesembolsosDto>(Error.AccesoDenegado);

        PeriodoAcademico? periodo = null;
        if (!string.IsNullOrWhiteSpace(consulta.Periodo))
        {
            var creado = PeriodoAcademico.Crear(consulta.Periodo);
            if (creado.EsFallo)
                return Result.Fallo<MisDesembolsosDto>(Error.Validacion(creado.Error.Mensaje));
            periodo = creado.Valor;
        }

        var resultado = await _queries.ObtenerMisDesembolsosAsync(becarioId, periodo, ct);
        if (resultado is null)
            return Result.Fallo<MisDesembolsosDto>(Error.NoEncontrado(
                periodo is null
                    ? "No se encontraron desembolsos ni beca asociada para su cuenta."
                    : $"No se encontraron desembolsos para el periodo {periodo.Codigo}."));

        return Result.Exito(resultado);
    }
}

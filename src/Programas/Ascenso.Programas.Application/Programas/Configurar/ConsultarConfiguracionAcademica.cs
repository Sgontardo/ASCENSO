using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using Ascenso.Programas.Domain.Universidades;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Configurar;

public sealed record CondicionAcademicaDto(
    string Nombre,
    int TipoDeDato,
    bool Obligatoria,
    bool EsPromedioMinimo,
    decimal? Minimo,
    decimal? Maximo,
    bool? ValorEsperado,
    string? CampoAcademico,
    string? Consecuencia);

public sealed record ConfiguracionAcademicaDto(
    Guid CoordinadorId,
    decimal EscalaMinima,
    decimal EscalaMaxima,
    bool IntercambioDeDatosHabilitado,
    bool ConvenioVigente,
    IReadOnlyList<CondicionAcademicaDto> Condiciones,
    string ConsecuenciaPorReporteNoEntregado,
    decimal? PromedioMinimoDeRenovacion,
    bool ExcepcionAConclusionAutomatica,
    int? DuracionMaximaDePausaEnDias);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ConsultarConfiguracionAcademicaQuery(Guid ProgramaId, Guid UniversidadId)
    : IRequest<Result<ConfiguracionAcademicaDto>>;

public sealed class ConsultarConfiguracionAcademicaHandler(
    IProgramaDeBecaRepository programas,
    IUniversidadAliadaRepository universidades,
    IReloj reloj)
    : IRequestHandler<ConsultarConfiguracionAcademicaQuery, Result<ConfiguracionAcademicaDto>>
{
    public async Task<Result<ConfiguracionAcademicaDto>> Handle(ConsultarConfiguracionAcademicaQuery consulta, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(consulta.ProgramaId, ct);
        if (programa is null || programa.Configuracion is null || programa.CoordinadorId == Guid.Empty)
            return Result.Failure<ConfiguracionAcademicaDto>(ProgramaErrors.NoEncontrado);

        if (programa.Configuracion.Universidades.All(u => u.UniversidadId != consulta.UniversidadId))
            return Result.Failure<ConfiguracionAcademicaDto>(ProgramaErrors.NoEncontrado);

        var universidad = await universidades.ObtenerPorIdAsync(consulta.UniversidadId, ct);
        if (universidad is null)
            return Result.Failure<ConfiguracionAcademicaDto>(UniversidadErrors.NoEncontrada);

        var configuracion = programa.Configuracion;
        var condiciones = configuracion.Condiciones.Select(c => new CondicionAcademicaDto(
            c.Nombre,
            (int)c.TipoDeDato,
            c.Obligatoria,
            c.EsPromedioMinimo,
            c.Minimo,
            c.Maximo,
            null,
            c.EsPromedioMinimo ? "Promedio" : null,
            c.Consecuencia?.ToString())).ToList();

        var consecuenciaPromedio = configuracion.Condiciones
            .FirstOrDefault(c => c.EsPromedioMinimo && c.Consecuencia is not null)?.Consecuencia?.ToString()
            ?? "LlamadoDeAtencion";

        var integracion = universidad.Integracion;
        var dto = new ConfiguracionAcademicaDto(
            programa.CoordinadorId,
            integracion?.EscalaMinima ?? 0m,
            integracion?.EscalaMaxima ?? 20m,
            integracion is not null,
            universidad.EstaDisponibleEn(FechaDeCaracas.De(reloj.Ahora)),
            condiciones,
            consecuenciaPromedio,
            configuracion.Renovacion?.PromedioMinimo,
            configuracion.Renovacion?.ExcepcionAConclusionAutomatica ?? false,
            configuracion.Plazos?.DuracionMaximaDePausaEnDias);

        return Result.Success(dto);
    }
}

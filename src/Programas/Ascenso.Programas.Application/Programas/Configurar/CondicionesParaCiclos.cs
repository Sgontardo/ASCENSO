using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Configurar;

public sealed record CondicionParaCiclo(string Nombre, string TipoDeDato, decimal? Minimo, decimal? Maximo,
    bool Obligatoria, string? Consecuencia);
public sealed record ElegibilidadParaCiclo(IReadOnlyList<Guid> UniversidadesIds, IReadOnlyList<Guid> CarrerasIds,
    string Cobertura, string Duracion, IReadOnlyList<UniversidadElegibleDto> Universidades,
    IReadOnlyList<CondicionParaCiclo> Condiciones, int? PorcentajeCobertura, decimal? MontoCobertura);
public sealed record CondicionesParaCicloDto(Guid Id, Guid CoordinadorId, string Estado, int CupoTotal,
    int CupoDisponible, int OfertasVigentes, int BecasVigentes, ElegibilidadParaCiclo Elegibilidad);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ConsultarCondicionesParaCiclo(Guid ProgramaId) : IRequest<Result<CondicionesParaCicloDto>>;

public sealed class ConsultarCondicionesParaCicloHandler(IProgramaDeBecaRepository programas)
    : IRequestHandler<ConsultarCondicionesParaCiclo, Result<CondicionesParaCicloDto>>
{
    public async Task<Result<CondicionesParaCicloDto>> Handle(ConsultarCondicionesParaCiclo consulta, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(consulta.ProgramaId, ct);
        if (programa is null)
            return Result.Failure<CondicionesParaCicloDto>(ProgramaErrors.NoEncontrado);

        var universidades = programa.Configuracion?.Universidades
            .Select(u => new UniversidadElegibleDto(u.UniversidadId, u.CarreraIds.ToArray())).ToArray() ?? [];
        var condiciones = programa.Configuracion?.Condiciones.Select(c => new CondicionParaCiclo(
            c.Nombre, c.TipoDeDato.ToString(), c.Minimo, c.Maximo, c.Obligatoria, c.Consecuencia?.ToString())).ToArray() ?? [];
        var elegibilidad = new ElegibilidadParaCiclo(universidades.Select(u => u.UniversidadId).ToArray(),
            universidades.SelectMany(u => u.CarreraIds).Distinct().ToArray(), programa.Cobertura.Tipo.ToString(),
            $"{programa.Duracion.Valor} periodos", universidades, condiciones,
            (programa.Cobertura as CoberturaParcial)?.Porcentaje,
            (programa.Cobertura as CoberturaMontoFijo)?.Monto.Valor);
        var reservas = programa.Reservas.Where(r => r.EstaVigente && r.OcupaCupo).ToArray();
        return Result.Success(new CondicionesParaCicloDto(programa.Id, programa.CoordinadorId, programa.Estado.ToString(),
            programa.Cupo.Valor, programa.CupoDisponible, reservas.Count(r => r.Origen == OrigenDeReserva.Oferta),
            reservas.Count(r => r.Origen == OrigenDeReserva.Beca), elegibilidad));
    }
}

using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Application.Universidades;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Programas.Reservas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Configurar;

public sealed record CondicionParaCiclo(string Nombre, string TipoDeDato, decimal? Minimo, decimal? Maximo,
    bool Obligatoria, string? Consecuencia);
public sealed record CarreraParaCiclo(Guid Id, string Nombre);
public sealed record UniversidadParaCiclo(Guid UniversidadId, IReadOnlyList<Guid> CarreraIds,
    string? Nombre, IReadOnlyList<CarreraParaCiclo> Carreras);
public sealed record ElegibilidadParaCiclo(IReadOnlyList<Guid> UniversidadesIds, IReadOnlyList<Guid> CarrerasIds,
    string Cobertura, string Duracion, IReadOnlyList<UniversidadParaCiclo> Universidades,
    IReadOnlyList<CondicionParaCiclo> Condiciones, int? PorcentajeCobertura, decimal? MontoCobertura, string NombrePrograma);
public sealed record CondicionesParaCicloDto(Guid Id, Guid CoordinadorId, string Estado, int CupoTotal,
    int CupoDisponible, int OfertasVigentes, int BecasVigentes, ElegibilidadParaCiclo Elegibilidad);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ConsultarCondicionesParaCiclo(Guid ProgramaId) : IRequest<Result<CondicionesParaCicloDto>>;

public sealed class ConsultarCondicionesParaCicloHandler(IProgramaDeBecaRepository programas, IUniversidadAliadaRepository universidades)
    : IRequestHandler<ConsultarCondicionesParaCiclo, Result<CondicionesParaCicloDto>>
{
    public async Task<Result<CondicionesParaCicloDto>> Handle(ConsultarCondicionesParaCiclo consulta, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(consulta.ProgramaId, ct);
        if (programa is null)
            return Result.Failure<CondicionesParaCicloDto>(ProgramaErrors.NoEncontrado);

        var seleccion = new List<UniversidadParaCiclo>();
        foreach (var aprobada in programa.Configuracion?.Universidades ?? [])
        {
            var universidad = await universidades.ObtenerPorIdAsync(aprobada.UniversidadId, ct);
            var carreras = universidad?.Carreras.Where(c => aprobada.CarreraIds.Contains(c.Id))
                .Select(c => new CarreraParaCiclo(c.Id, c.Nombre.Valor)).ToArray() ?? [];
            seleccion.Add(new UniversidadParaCiclo(aprobada.UniversidadId, aprobada.CarreraIds.ToArray(),
                universidad?.Nombre.Valor, carreras));
        }
        var condiciones = programa.Configuracion?.Condiciones.Select(c => new CondicionParaCiclo(
            c.Nombre, c.TipoDeDato.ToString(), c.Minimo, c.Maximo, c.Obligatoria, c.Consecuencia?.ToString())).ToArray() ?? [];
        var elegibilidad = new ElegibilidadParaCiclo(seleccion.Select(u => u.UniversidadId).ToArray(),
            seleccion.SelectMany(u => u.CarreraIds).Distinct().ToArray(), programa.Cobertura.Tipo.ToString(),
            $"{programa.Duracion.Valor} periodos", seleccion, condiciones,
            (programa.Cobertura as CoberturaParcial)?.Porcentaje,
            (programa.Cobertura as CoberturaMontoFijo)?.Monto.Valor, programa.Nombre.Valor);
        var reservas = programa.Reservas.Where(r => r.EstaVigente && r.OcupaCupo).ToArray();
        return Result.Success(new CondicionesParaCicloDto(programa.Id, programa.CoordinadorId, programa.Estado.ToString(),
            programa.Cupo.Valor, programa.CupoDisponible, reservas.Count(r => r.Origen == OrigenDeReserva.Oferta),
            reservas.Count(r => r.Origen == OrigenDeReserva.Beca), elegibilidad));
    }
}

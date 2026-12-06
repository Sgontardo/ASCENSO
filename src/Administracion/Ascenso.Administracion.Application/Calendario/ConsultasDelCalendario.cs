using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Calendario;
using Ascenso.Administracion.Domain.Comun;
using MediatR;

namespace Ascenso.Administracion.Application.Calendario;

// Servicio abierto del calendario (consumido por todas las áreas). Los periodos Anteriores siguen disponibles
// para los filtros (CA-78.5).

public sealed record ObtenerPeriodoActual : IRequest<Result<PeriodoDto>>, IConsulta;

public sealed record ObtenerPeriodoPorCodigo(string Codigo) : IRequest<Result<PeriodoDto>>, IConsulta;

public sealed record ObtenerPeriodoPorId(Guid Id) : IRequest<Result<PeriodoDto>>, IConsulta;

public sealed record ListarPeriodos(DateOnly? Desde, DateOnly? Hasta) : IRequest<Result<IReadOnlyList<PeriodoDto>>>, IConsulta;

internal sealed class ConsultasDelCalendario :
    IRequestHandler<ObtenerPeriodoActual, Result<PeriodoDto>>,
    IRequestHandler<ObtenerPeriodoPorCodigo, Result<PeriodoDto>>,
    IRequestHandler<ObtenerPeriodoPorId, Result<PeriodoDto>>,
    IRequestHandler<ListarPeriodos, Result<IReadOnlyList<PeriodoDto>>>
{
    private readonly ILecturaDelCalendario _lectura;

    public ConsultasDelCalendario(ILecturaDelCalendario lectura) => _lectura = lectura;

    public async Task<Result<PeriodoDto>> Handle(ObtenerPeriodoActual consulta, CancellationToken ct) =>
        await _lectura.ActualAsync(ct) is { } periodo ? periodo : CalendarioErrors.PeriodoActualNoEncontrado;

    public async Task<Result<PeriodoDto>> Handle(ObtenerPeriodoPorCodigo consulta, CancellationToken ct)
    {
        var codigo = CodigoDePeriodo.Crear(consulta.Codigo);
        if (codigo.EsFallo) return codigo.Error;
        return await _lectura.PorCodigoAsync(codigo.Valor.Valor, ct) is { } periodo
            ? periodo
            : CalendarioErrors.PeriodoNoEncontrado(codigo.Valor.Valor);
    }

    public async Task<Result<PeriodoDto>> Handle(ObtenerPeriodoPorId consulta, CancellationToken ct) =>
        await _lectura.PorIdAsync(new PeriodoId(consulta.Id), ct) is { } periodo
            ? periodo
            : CalendarioErrors.PeriodoNoEncontrado(consulta.Id.ToString());

    public async Task<Result<IReadOnlyList<PeriodoDto>>> Handle(ListarPeriodos consulta, CancellationToken ct) =>
        Result.Exito(await _lectura.ListarAsync(consulta.Desde, consulta.Hasta, ct));
}

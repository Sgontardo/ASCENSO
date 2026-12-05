using Ascenso.Evaluacion.Application.Abstracciones;
using Ascenso.Evaluacion.Domain.Ciclos;
using Ascenso.Evaluacion.Domain.Comun;
using Ascenso.Evaluacion.Domain.ListasDeEspera;
using FluentValidation;
using MediatR;

namespace Ascenso.Evaluacion.Application.ListasDeEspera.Vencimiento;

/// <summary>
/// Cierra la lista de espera vencida de un ciclo (HU-25 CA-25.1, RD-105, RD-108, RD-110): toma
/// <c>FOR UPDATE</c> sobre el ciclo para serializar el cierre con las propuestas y retiros del mismo ciclo,
/// cierra el agregado y devuelve las postulaciones rechazadas; la bitácora y el outbox se confirman en la
/// misma transacción del comando. Es idempotente si la lista ya estaba cerrada (FA-3).
/// </summary>
public sealed record CerrarListaDeEsperaVencida(Guid CicloId)
    : IRequest<Result<ResultadoDeCierreDeListaDto>>, IComando;

public sealed class CerrarListaDeEsperaVencidaValidator : AbstractValidator<CerrarListaDeEsperaVencida>
{
    public CerrarListaDeEsperaVencidaValidator()
    {
        RuleFor(c => c.CicloId).NotEmpty().WithMessage("Debe indicar el ciclo.");
    }
}

public sealed class CerrarListaDeEsperaVencidaHandler
    : IRequestHandler<CerrarListaDeEsperaVencida, Result<ResultadoDeCierreDeListaDto>>
{
    public const string Nombre = nameof(CerrarListaDeEsperaVencida);

    private readonly ICicloDeEvaluacionRepository _ciclos;
    private readonly IListaDeEsperaRepository _listas;
    private readonly IReloj _reloj;

    public CerrarListaDeEsperaVencidaHandler(
        ICicloDeEvaluacionRepository ciclos,
        IListaDeEsperaRepository listas,
        IReloj reloj)
    {
        _ciclos = ciclos;
        _listas = listas;
        _reloj = reloj;
    }

    public async Task<Result<ResultadoDeCierreDeListaDto>> Handle(
        CerrarListaDeEsperaVencida c, CancellationToken ct)
    {
        // RD-110: mismo orden de bloqueo que ProponerSiguiente y Retirar (FOR UPDATE sobre el ciclo).
        var ciclo = await _ciclos.ObtenerParaModificar(new CicloId(c.CicloId), ct);
        if (ciclo is null)
            return CicloErrors.NoEncontrado;

        var lista = await _listas.ObtenerDelCiclo(ciclo.Id, ct);
        if (lista is null)
            return ListaDeEsperaErrors.NoEncontrado;

        if (lista.EstaCerrada)
            return new ResultadoDeCierreDeListaDto(YaCerrada: true, CantidadDeRechazadas: 0, Array.Empty<Guid>());

        var cierre = lista.Cerrar(_reloj.Ahora);
        if (cierre.EsFallo)
            return cierre.Error;

        return new ResultadoDeCierreDeListaDto(
            YaCerrada: false,
            CantidadDeRechazadas: cierre.Valor.Count,
            Rechazadas: cierre.Valor.Select(p => p.Valor).ToList());
    }
}

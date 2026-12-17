using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Configurar;

public sealed record ResponsableDeProgramaDto(string Nombre, Guid CoordinadorId);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ConsultarResponsableDePrograma(Guid ProgramaId) : IRequest<Result<ResponsableDeProgramaDto>>;

public sealed class ConsultarResponsableDeProgramaHandler(IProgramaDeBecaRepository programas)
    : IRequestHandler<ConsultarResponsableDePrograma, Result<ResponsableDeProgramaDto>>
{
    public async Task<Result<ResponsableDeProgramaDto>> Handle(ConsultarResponsableDePrograma consulta, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(consulta.ProgramaId, ct);
        return programa is null
            ? Result.Failure<ResponsableDeProgramaDto>(ProgramaErrors.NoEncontrado)
            : Result.Success(new ResponsableDeProgramaDto(programa.Nombre.Valor, programa.CoordinadorId));
    }
}

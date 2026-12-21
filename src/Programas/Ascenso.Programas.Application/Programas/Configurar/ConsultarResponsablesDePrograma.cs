using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Configurar;

public sealed record ContactoDeUsuario(Guid UsuarioId, string Nombre, string Correo);

/// <summary>Puerto hacia Administración (Área 7): GET /internos/usuarios/{id}/contacto.</summary>
public interface IConsultaContactoUsuario
{
    Task<ContactoDeUsuario?> ObtenerAsync(Guid usuarioId, CancellationToken ct = default);
}

public sealed record CoordinadorDeProgramaResponsableDto(Guid UsuarioId, string Nombre, string Correo);

public sealed record ResponsablesDeProgramaDto(
    Guid ProgramaId,
    IReadOnlyList<CoordinadorDeProgramaResponsableDto> Coordinadores,
    object? Direccion = null);

[RequiereTipoDeUsuario(TiposDeUsuario.Integracion)]
public sealed record ConsultarResponsablesDePrograma(Guid ProgramaId) : IRequest<Result<ResponsablesDeProgramaDto>>;

public sealed class ConsultarResponsablesDeProgramaHandler(
    IProgramaDeBecaRepository programas,
    IConsultaContactoUsuario contactos)
    : IRequestHandler<ConsultarResponsablesDePrograma, Result<ResponsablesDeProgramaDto>>
{
    private static readonly Error AdministracionNoDisponible = new("Integracion.AdministracionNoDisponible",
        "No se pudo resolver el contacto del coordinador en Administración.");

    public async Task<Result<ResponsablesDeProgramaDto>> Handle(ConsultarResponsablesDePrograma consulta, CancellationToken ct)
    {
        var programa = await programas.ObtenerPorIdAsync(consulta.ProgramaId, ct);
        if (programa is null)
            return Result.Failure<ResponsablesDeProgramaDto>(ProgramaErrors.NoEncontrado);

        try
        {
            var contacto = await contactos.ObtenerAsync(programa.CoordinadorId, ct);
            if (contacto is null || string.IsNullOrWhiteSpace(contacto.Nombre) || string.IsNullOrWhiteSpace(contacto.Correo))
                return Result.Failure<ResponsablesDeProgramaDto>(AdministracionNoDisponible);

            return Result.Success(new ResponsablesDeProgramaDto(programa.Id,
                [new CoordinadorDeProgramaResponsableDto(programa.CoordinadorId, contacto.Nombre, contacto.Correo)],
                null));
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return Result.Failure<ResponsablesDeProgramaDto>(AdministracionNoDisponible);
        }
    }
}

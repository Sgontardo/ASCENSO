using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using Ascenso.Postulaciones.Domain.Postulantes;
using MediatR;

namespace Ascenso.Postulaciones.Application.Postulantes.Consultas;

public sealed record ContactoDePersonaDto(
    Guid PersonaId,
    Guid? CuentaId,
    string Nombre,
    string Correo,
    string? Telefono);

public sealed record ObtenerContactoInterno(Guid PersonaId) : IConsulta<ContactoDePersonaDto>;

public sealed class ObtenerContactoInternoHandler(
    IRepositorioDePostulantes postulantes,
    INombreDeCuentaPort nombres)
    : IRequestHandler<ObtenerContactoInterno, Result<ContactoDePersonaDto>>
{
    public static readonly Error IdInvalido = Error.Validacion(
        "Persona.IdInvalido", "El identificador de la persona es inválido.");

    public static readonly Error NombreNoDisponible = Error.ServicioNoDisponible(
        "Perfil.NombreNoDisponible", "No se pudo obtener el nombre de la cuenta.");

    public async Task<Result<ContactoDePersonaDto>> Handle(ObtenerContactoInterno consulta, CancellationToken ct)
    {
        if (consulta.PersonaId == Guid.Empty)
            return IdInvalido;

        var postulante = await postulantes.ObtenerPorIdAsync(PostulanteId.Desde(consulta.PersonaId), ct);
        if (postulante is null)
            return PostulanteErrors.NoEncontrado;

        if (!Guid.TryParse(postulante.CuentaId.Valor, out var cuentaId) || cuentaId == Guid.Empty)
            return NombreNoDisponible;

        Result<NombreDePersonaDto> nombre;
        try
        {
            nombre = await nombres.Obtener(cuentaId, ct);
        }
        catch (Exception ex) when (!ct.IsCancellationRequested
            && ex is HttpRequestException or TaskCanceledException or TimeoutException)
        {
            return NombreNoDisponible;
        }
        if (nombre is null || nombre.EsFallido || string.IsNullOrWhiteSpace(nombre.Valor.Nombre))
            return nombre?.EsFallido == true ? nombre.Error : NombreNoDisponible;

        var telefono = string.IsNullOrWhiteSpace(postulante.Contacto.Telefono)
            ? null
            : postulante.Contacto.Telefono;
        return new ContactoDePersonaDto(
            consulta.PersonaId,
            cuentaId,
            nombre.Valor.Nombre,
            postulante.Contacto.Correo,
            telefono);
    }
}

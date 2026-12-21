using Ascenso.Postulaciones.Application.Abstracciones;
using Ascenso.Postulaciones.Domain.Comun;
using MediatR;

namespace Ascenso.Postulaciones.Application.Postulantes.Consultas;

public sealed record PostulanteParaConflictoDto(
    Guid PersonaId,
    Guid? PostulacionId,
    string Nombre,
    string Identificacion,
    Guid? ProgramaId,
    string? NombrePrograma);

public sealed record BuscarPostulantesParaConflictoQuery(
    string? Termino,
    Guid? ProgramaId,
    bool EsServicioInterno) : IConsulta<IReadOnlyList<PostulanteParaConflictoDto>>;

public interface IBusquedaDePostulantes
{
    Task<IReadOnlyList<PostulanteParaConflictoDto>> BuscarAsync(
        string termino,
        Guid? programaId,
        IReadOnlyCollection<Guid>? programasPermitidos,
        CancellationToken ct = default);
}

public sealed class BuscarPostulantesParaConflictoQueryHandler(
    IContextoDeUsuario usuario,
    IAutorizacion autorizacion,
    IBusquedaDePostulantes busqueda)
    : IRequestHandler<BuscarPostulantesParaConflictoQuery, Result<IReadOnlyList<PostulanteParaConflictoDto>>>
{
    public static readonly Error TerminoInvalido = Error.Validacion(
        "Busqueda.TerminoInvalido", "El término de búsqueda debe tener al menos 2 caracteres.");

    public async Task<Result<IReadOnlyList<PostulanteParaConflictoDto>>> Handle(
        BuscarPostulantesParaConflictoQuery consulta, CancellationToken ct)
    {
        var termino = consulta.Termino?.Trim();
        if (string.IsNullOrWhiteSpace(termino) || termino.Length < 2)
            return Result.Fallo<IReadOnlyList<PostulanteParaConflictoDto>>(TerminoInvalido);

        IReadOnlyCollection<Guid>? programasPermitidos = null;
        if (!consulta.EsServicioInterno)
        {
            if (string.IsNullOrWhiteSpace(usuario.CuentaId))
                return Result.Fallo<IReadOnlyList<PostulanteParaConflictoDto>>(AutorizacionErrors.SinPermiso);
            _ = Guid.TryParse(usuario.CuentaId, out var usuarioId);

            Result<ContextoDeAutorizacion> accesoResultado;
            try
            {
                accesoResultado = await autorizacion.ObtenerAsync(
                    usuarioId, usuario.RolParaAutorizacion(), ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested
                && ex is HttpRequestException or TaskCanceledException or TimeoutException)
            {
                return Result.Fallo<IReadOnlyList<PostulanteParaConflictoDto>>(AutorizacionErrors.NoDisponible);
            }
            if (accesoResultado.EsFallido)
                return Result.Fallo<IReadOnlyList<PostulanteParaConflictoDto>>(accesoResultado.Error);

            var acceso = accesoResultado.Valor;
            if (!acceso.Activo || !acceso.Tiene(PermisosDePostulaciones.DeclararConflictoDeInteres))
                return Result.Fallo<IReadOnlyList<PostulanteParaConflictoDto>>(AutorizacionErrors.SinPermiso);

            if (consulta.ProgramaId.HasValue)
            {
                if (!acceso.CubrePrograma(consulta.ProgramaId.Value))
                    return Result.Fallo<IReadOnlyList<PostulanteParaConflictoDto>>(AutorizacionErrors.SinPermiso);
                programasPermitidos = new[] { consulta.ProgramaId.Value };
            }
            else if (!acceso.AlcanceTodos)
            {
                if (acceso.Programas.Count == 0)
                    return Result.Exito<IReadOnlyList<PostulanteParaConflictoDto>>(
                        Array.Empty<PostulanteParaConflictoDto>());
                programasPermitidos = acceso.Programas.ToArray();
            }
        }
        else if (consulta.ProgramaId.HasValue)
        {
            programasPermitidos = new[] { consulta.ProgramaId.Value };
        }

        try
        {
            return Result.Exito(await busqueda.BuscarAsync(
                termino, consulta.ProgramaId, programasPermitidos, ct));
        }
        catch (Exception) when (!ct.IsCancellationRequested)
        {
            return Error.ServicioNoDisponible(
                "Busqueda.NoDisponible", "No se pudo completar la búsqueda de postulantes.");
        }
    }
}

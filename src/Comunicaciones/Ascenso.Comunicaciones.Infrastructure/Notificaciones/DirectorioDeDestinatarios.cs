using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Notificaciones;
using Microsoft.Extensions.Configuration;

namespace Ascenso.Comunicaciones.Infrastructure.Notificaciones;

/// <summary>
/// Solo Development: directorio leído de <c>DirectorioSimulado</c>.
/// <list type="bullet">
/// <item><c>Contactos:n</c> con <c>Id</c> (PostulanteId, BecarioId o UsuarioId), <c>CuentaId</c>, <c>Nombre</c>, <c>Correo</c>.
/// Un id que no está en la lista se resuelve a la misma cuenta, sin correo.</item>
/// <item><c>Roles:{rol}:n</c> con los UsuarioId de ese rol, y <c>Coordinadores:{programaId}</c> con el UsuarioId del
/// coordinador del programa; estos deben estar también en <c>Contactos</c> para tener nombre y correo.</item>
/// </list>
/// </summary>
internal sealed class DirectorioDeDestinatariosSimulado : IDirectorioDeDestinatarios
{
    public const string ClaveUsar = "DirectorioDeDestinatarios:UsarSimulado";
    public const string Seccion = "DirectorioSimulado";

    private readonly IConfiguration _seccion;

    public DirectorioDeDestinatariosSimulado(IConfiguration configuracion) => _seccion = configuracion.GetSection(Seccion);

    public Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverAsync(DestinatarioSolicitado destinatario, CancellationToken ct = default)
    {
        IReadOnlyList<DestinatarioResuelto> resueltos = destinatario.Clase switch
        {
            ClaseDeDestinatario.Postulante => new[] { Contacto(destinatario.Id!.Value, TipoDeDestinatario.Postulante) },
            ClaseDeDestinatario.Becario => new[] { Contacto(destinatario.Id!.Value, TipoDeDestinatario.Becario) },
            ClaseDeDestinatario.Usuario => new[] { Contacto(destinatario.Id!.Value, TipoDeDestinatario.Interno) },
            ClaseDeDestinatario.Rol => _seccion.GetSection($"Roles:{destinatario.Rol}").GetChildren()
                .Select(u => Contacto(Guid.Parse(u.Value!), TipoDeDestinatario.Interno)).ToList(),
            ClaseDeDestinatario.CoordinadorDelPrograma => _seccion[$"Coordinadores:{destinatario.Id}"] is { } coordinador
                ? new[] { Contacto(Guid.Parse(coordinador), TipoDeDestinatario.Interno) }
                : Array.Empty<DestinatarioResuelto>(),
            _ => Array.Empty<DestinatarioResuelto>()
        };
        return Task.FromResult(Result.Exito(resueltos));
    }

    private DestinatarioResuelto Contacto(Guid id, TipoDeDestinatario tipo)
    {
        var contacto = _seccion.GetSection("Contactos").GetChildren().FirstOrDefault(c => Guid.Parse(c["Id"]!) == id);
        return contacto is null
            ? new DestinatarioResuelto(new UsuarioId(id), tipo, "Usuario de prueba", null)
            : new DestinatarioResuelto(new UsuarioId(Guid.Parse(contacto["CuentaId"] ?? contacto["Id"]!)), tipo,
                contacto["Nombre"] ?? "Usuario de prueba", contacto["Correo"]);
    }
}

/// <summary>
/// Fuera de desarrollo, mientras las Áreas 1, 3 y 7 no expongan la consulta de contactos (cuenta, nombre y correo),
/// no se puede resolver a nadie: el evento queda en la bandeja y se reintenta, para no perder el aviso.
/// </summary>
internal sealed class DirectorioDeDestinatariosNoDisponible : IDirectorioDeDestinatarios
{
    public static readonly Error NoDisponible = new("Integracion.DirectorioDeDestinatariosNoDisponible",
        "Todavía no hay un directorio de contactos configurado para resolver a los destinatarios.");

    public Task<Result<IReadOnlyList<DestinatarioResuelto>>> ResolverAsync(DestinatarioSolicitado destinatario, CancellationToken ct = default) =>
        Task.FromResult(Result.Fallo<IReadOnlyList<DestinatarioResuelto>>(NoDisponible));
}

using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Usuarios;
using MediatR;

namespace Ascenso.Administracion.Application.Autorizacion;

/// <summary>
/// Permisos y alcance de la sesión actual (HU-77, nota de diseño): el portal los usa para ocultar los botones de las
/// operaciones que el usuario no puede hacer. Salen de la misma fuente que usa <c>AutorizacionBehavior</c>, así que la
/// interfaz coincide con lo que decide el servidor, que sigue verificando cada operación.
/// </summary>
public sealed record ConsultarMisPermisos : IRequest<Result<MisPermisosDto>>, IConsulta;

public sealed record MisPermisosDto(
    Guid UsuarioId, ClaseDeSujeto Clase, bool Activo, string? Tipo, bool RequiereSegundoFactor,
    IReadOnlyList<string> Permisos, TipoDeAlcance Alcance, IReadOnlyList<Guid> Programas);

internal sealed class ConsultaDeMisPermisos : IRequestHandler<ConsultarMisPermisos, Result<MisPermisosDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IFuenteDeContextoDeAutorizacion _fuente;

    public ConsultaDeMisPermisos(IUsuarioActual usuario, IFuenteDeContextoDeAutorizacion fuente)
    {
        _usuario = usuario;
        _fuente = fuente;
    }

    public async Task<Result<MisPermisosDto>> Handle(ConsultarMisPermisos consulta, CancellationToken ct)
    {
        var c = await _fuente.ObtenerAsync(_usuario.Id, new[] { _usuario.Rol }, ct);
        return new MisPermisosDto(c.UsuarioId, c.Clase, c.Activo, c.Tipo, c.RequiereSegundoFactor,
            c.Permisos.Order(StringComparer.Ordinal).ToList(), c.Alcance, c.Programas.ToList());
    }
}

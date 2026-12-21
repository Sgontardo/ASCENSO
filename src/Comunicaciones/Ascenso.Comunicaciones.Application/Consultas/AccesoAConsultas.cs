using Ascenso.Comunicaciones.Application.Abstracciones;
using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;

namespace Ascenso.Comunicaciones.Application.Consultas;

/// <summary>
/// Quién atiende una consulta (I-C4, I-C6, HU-76 / HU-77): se consulta el contexto vigente de autorización del
/// Área 7 en cada operación y se combinan sus conflictos y alternos con los eventos locales. El Administrador
/// financiero solo atiende consultas derivadas a él; el resto puede atender si es alterno del solicitante o si no
/// tiene conflicto con él y su alcance cubre el programa del expediente.
/// </summary>
internal sealed class AccesoAConsultas
{
    public const string RolCoordinador = "Coordinador";
    public const string RolDireccion = "Direccion";

    private readonly IDirectorioDeDestinatarios _directorio;
    private readonly IConflictosConocidos _conflictos;
    private readonly IAutorizacion _autorizacion;
    private readonly Dictionary<Guid, IReadOnlyList<UsuarioId>> _coordinadores = new();

    public AccesoAConsultas(IDirectorioDeDestinatarios directorio, IConflictosConocidos conflictos, IAutorizacion autorizacion)
    {
        _directorio = directorio;
        _conflictos = conflictos;
        _autorizacion = autorizacion;
    }

    /// <summary>El rol con el que esta persona atiende la consulta, o acceso denegado (FA-2, CA-66.4).</summary>
    public async Task<Result<string>> RolParaAtenderAsync(Guid programaId, Guid personaId, string? derivadaA, UsuarioId usuario, string rol,
        CancellationToken ct)
    {
        var contexto = await _autorizacion.ObtenerAsync(usuario, rol, ct);
        if (contexto.EsFallo) return contexto.Error;
        var acceso = contexto.Valor;
        if (!acceso.Tiene(PermisosDeComunicaciones.ResponderConsultas))
            return Error.AccesoDenegado;

        if (acceso.Tipo == Consulta.RolAdministradorFinanciero)
            return derivadaA == Consulta.RolAdministradorFinanciero ? Consulta.RolAdministradorFinanciero : Error.AccesoDenegado;

        if (acceso.PostulantesComoAlterno?.Contains(personaId) == true
            || (await _conflictos.AlternosAsync(personaId, ct)).Contains(usuario))
            return rol;

        var tieneConflicto = acceso.PersonasConConflicto?.Contains(personaId) == true
                             || await _conflictos.TieneConflictoAsync(usuario, personaId, ct);
        if (tieneConflicto || !acceso.CubrePrograma(programaId))
            return Error.AccesoDenegado;

        return rol;
    }

    /// <summary>A quién avisar: los alternos del solicitante y los coordinadores del programa sin conflicto con él.</summary>
    public async Task<Result<(IReadOnlyList<UsuarioId> Responsables, bool HayConflictoSinAlterno)>> ResponsablesAsync(Guid programaId,
        Guid personaId, CancellationToken ct)
    {
        var alternos = await _conflictos.AlternosAsync(personaId, ct);
        var coordinadores = await CoordinadoresAsync(programaId, ct);
        if (coordinadores.EsFallo) return coordinadores.Error;
        var sinConflicto = new List<UsuarioId>();
        var conConflicto = false;
        foreach (var coordinador in coordinadores.Valor)
            if (await _conflictos.TieneConflictoAsync(coordinador, personaId, ct)) conConflicto = true;
            else sinConflicto.Add(coordinador);
        var responsables = alternos.Concat(sinConflicto).Distinct().ToList();
        return (responsables, conConflicto && alternos.Count == 0);
    }

    public async Task<Result<IReadOnlyList<UsuarioId>>> CoordinadoresAsync(Guid programaId, CancellationToken ct)
    {
        if (_coordinadores.TryGetValue(programaId, out var conocidos)) return Result.Exito(conocidos);
        var resueltos = await _directorio.ResolverAsync(DestinatarioSolicitado.CoordinadorDe(programaId), ct);
        if (resueltos.EsFallo) return resueltos.Error;
        IReadOnlyList<UsuarioId> ids = resueltos.Valor.Select(r => r.CuentaId).ToList();
        _coordinadores[programaId] = ids;
        return Result.Exito(ids);
    }
}

using Ascenso.Comunicaciones.Application.Notificaciones;
using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;

namespace Ascenso.Comunicaciones.Application.Consultas;

/// <summary>
/// Quién atiende una consulta (I-C4, I-C6): el Coordinador responsable del programa del expediente (Área 3, por el
/// directorio) salvo que haya declarado un conflicto de interés con el solicitante; el responsable alterno que la
/// Dirección asignó para ese solicitante; y el Administrador financiero si se le derivó.
/// </summary>
internal sealed class AccesoAConsultas
{
    public const string RolCoordinador = "Coordinador";
    public const string RolDireccion = "Direccion";

    private readonly IDirectorioDeDestinatarios _directorio;
    private readonly IConflictosConocidos _conflictos;
    private readonly Dictionary<Guid, IReadOnlyList<UsuarioId>> _coordinadores = new();

    public AccesoAConsultas(IDirectorioDeDestinatarios directorio, IConflictosConocidos conflictos)
    {
        _directorio = directorio;
        _conflictos = conflictos;
    }

    /// <summary>El rol con el que esta persona atiende la consulta, o acceso denegado (FA-2, CA-66.4).</summary>
    public async Task<Result<string>> RolParaAtenderAsync(Guid programaId, Guid personaId, string? derivadaA, UsuarioId usuario, string rol,
        CancellationToken ct)
    {
        if (rol == Consulta.RolAdministradorFinanciero)
            return derivadaA == Consulta.RolAdministradorFinanciero ? rol : Error.AccesoDenegado;
        if ((await _conflictos.AlternosAsync(personaId, ct)).Contains(usuario))
            return rol;
        if (rol != RolCoordinador || await _conflictos.TieneConflictoAsync(usuario, personaId, ct))
            return Error.AccesoDenegado;
        var coordinadores = await CoordinadoresAsync(programaId, ct);
        if (coordinadores.EsFallo) return coordinadores.Error;
        return coordinadores.Valor.Contains(usuario) ? rol : Error.AccesoDenegado;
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

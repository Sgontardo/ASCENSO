using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Application.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using MediatR;

namespace Ascenso.Administracion.Application.Conflictos;

/// <summary>
/// ¿El usuario declaró (o tiene registrado) un conflicto con el postulante? Es el servicio abierto que consume
/// Evaluación (HU-22 RD-93) y el paso 6 del servicio de autorización.
/// </summary>
public sealed record ConsultarConflictoDeInteres(Guid DeclaranteId, Guid PostulanteId) : IRequest<Result<TieneConflictoDto>>, IConsulta;

/// <summary>Conflictos que declaró el usuario actual.</summary>
[RequierePermiso(Domain.Usuarios.Permisos.DeclararConflictoDeInteres)]
public sealed record ListarMisConflictos : IRequest<Result<IReadOnlyList<ConflictoDto>>>, IConsulta;

/// <summary>Bandeja de reasignaciones de la Dirección, opcionalmente filtrada por estado.</summary>
[RequierePermiso(Domain.Usuarios.Permisos.GestionarUsuarios)]
public sealed record ListarReasignaciones(EstadoDeReasignacion? Estado) : IRequest<Result<IReadOnlyList<ResponsableAlternoDto>>>, IConsulta;

internal sealed class ConsultasDeConflictos :
    IRequestHandler<ConsultarConflictoDeInteres, Result<TieneConflictoDto>>,
    IRequestHandler<ListarMisConflictos, Result<IReadOnlyList<ConflictoDto>>>,
    IRequestHandler<ListarReasignaciones, Result<IReadOnlyList<ResponsableAlternoDto>>>
{
    private readonly ILecturaDeConflictos _lectura;
    private readonly IUsuarioActual _usuario;

    public ConsultasDeConflictos(ILecturaDeConflictos lectura, IUsuarioActual usuario)
    {
        _lectura = lectura;
        _usuario = usuario;
    }

    public async Task<Result<TieneConflictoDto>> Handle(ConsultarConflictoDeInteres consulta, CancellationToken ct)
    {
        if (consulta.DeclaranteId == Guid.Empty || consulta.PostulanteId == Guid.Empty)
            return Error.Validacion("Indique declaranteId y postulanteId.");

        return new TieneConflictoDto(await _lectura.TieneConflictoAsync(
            new UsuarioId(consulta.DeclaranteId), new PersonaId(consulta.PostulanteId), ct));
    }

    public async Task<Result<IReadOnlyList<ConflictoDto>>> Handle(ListarMisConflictos consulta, CancellationToken ct) =>
        Result.Exito(await _lectura.DeclaradosPorAsync(_usuario.Id, ct));

    public async Task<Result<IReadOnlyList<ResponsableAlternoDto>>> Handle(ListarReasignaciones consulta, CancellationToken ct) =>
        Result.Exito(await _lectura.ReasignacionesAsync(consulta.Estado, ct));
}

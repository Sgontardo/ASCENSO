using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Conflictos;
using FluentValidation;
using MediatR;

namespace Ascenso.Administracion.Application.Conflictos;

// Comandos de la HU-79 (docs/ddd/area-7/08-agregado-conflicto-de-interes.md §4). No hay comandos para editar ni
// retirar un conflicto: es irreversible (CA-79.3).

/// <summary>Declaración de un Coordinador o de la Dirección: exige causa, explicación y confirmación (paso 4).</summary>
public sealed record DeclararConflictoDeInteres(
    Guid PostulanteId, CausaDeConflicto? Causa, string? Explicacion, bool Confirmado, Guid? OrigenId)
    : IRequest<Result<ConflictoDeclaradoDto>>, IComando;

/// <summary>La Dirección asigna el responsable alterno de una reasignación pendiente (paso 6).</summary>
public sealed record AsignarResponsableAlterno(Guid ResponsableAlternoId, Guid AlternoId) : IRequest<Result>, IComando;

/// <summary>
/// Conflicto que un Miembro del comité declaró en Evaluación (HU-17 FA-1), recibido por evento (HU-79 FA-5).
/// Idempotente: devuelve false si la pareja ya estaba registrada.
/// </summary>
public sealed record ConsolidarConflictoDelComite(
    Guid EvaluadorId, Guid PostulanteId, CausaDeConflicto Causa, string? Explicacion, Guid? PostulacionId,
    DateTimeOffset DeclaradoEn) : IRequest<Result<bool>>, IComando;

internal sealed class ValidadorDeDeclaracion : AbstractValidator<DeclararConflictoDeInteres>
{
    public ValidadorDeDeclaracion()
    {
        RuleFor(c => c.Confirmado).Equal(true)
            .WithMessage("Confirme la declaración: una vez registrado, el conflicto de interés no se puede retirar.");
        RuleFor(c => c.PostulanteId).NotEmpty().WithMessage(ConflictosErrors.PostulanteRequerido.Descripcion);
        RuleFor(c => c.Causa).NotNull().IsInEnum().WithMessage(ConflictosErrors.CausaInvalida.Descripcion);
        RuleFor(c => c.Explicacion).NotEmpty().WithMessage(ConflictosErrors.ExplicacionRequerida.Descripcion)
            .MaximumLength(ConflictoDeInteres.LongitudMaximaDeExplicacion)
            .WithMessage(ConflictosErrors.ExplicacionMuyLarga.Descripcion);
    }
}

internal sealed class ManejadoresDeConflictos :
    IRequestHandler<DeclararConflictoDeInteres, Result<ConflictoDeclaradoDto>>,
    IRequestHandler<AsignarResponsableAlterno, Result>,
    IRequestHandler<ConsolidarConflictoDelComite, Result<bool>>
{
    private readonly IConflictosDeInteresRepository _conflictos;
    private readonly IResponsablesAlternosRepository _reasignaciones;
    private readonly IDirectorioDePersonal _directorio;
    private readonly IUsuarioActual _usuario;
    private readonly IReloj _reloj;

    public ManejadoresDeConflictos(
        IConflictosDeInteresRepository conflictos, IResponsablesAlternosRepository reasignaciones,
        IDirectorioDePersonal directorio, IUsuarioActual usuario, IReloj reloj)
    {
        _conflictos = conflictos;
        _reasignaciones = reasignaciones;
        _directorio = directorio;
        _usuario = usuario;
        _reloj = reloj;
    }

    public async Task<Result<ConflictoDeclaradoDto>> Handle(DeclararConflictoDeInteres comando, CancellationToken ct)
    {
        if (RolDe(_usuario.Rol) is not { } rol)
            return Error.AccesoDenegado;

        var postulante = new PersonaId(comando.PostulanteId);
        if (await _conflictos.ExisteAsync(_usuario.Id, postulante, ct))
            return ConflictosErrors.YaDeclarado; // HU-79 FA-4

        var ahora = _reloj.Ahora;
        var conflicto = ConflictoDeInteres.Declarar(
            _usuario.Id, rol, postulante, comando.Causa!.Value, comando.Explicacion, comando.OrigenId, ahora);
        if (conflicto.EsFallo)
            return conflicto.Error;
        _conflictos.Agregar(conflicto.Valor);

        var reasignacion = ResponsableAlterno.PendientePara(conflicto.Valor, ahora);
        _reasignaciones.Agregar(reasignacion);

        return new ConflictoDeclaradoDto(conflicto.Valor.Id.Valor, reasignacion.Id.Valor);
    }

    public async Task<Result> Handle(AsignarResponsableAlterno comando, CancellationToken ct)
    {
        if (_usuario.Rol != nameof(RolDelPersonal.Direccion))
            return Error.AccesoDenegado;

        if (await _reasignaciones.ObtenerAsync(new ResponsableAlternoId(comando.ResponsableAlternoId), ct) is not { } reasignacion)
            return ConflictosErrors.ResponsableAlternoNoEncontrado;

        var alterno = new UsuarioId(comando.AlternoId);
        var rolDelAlterno = await _directorio.RolActivoAsync(alterno, ct);
        if (rolDelAlterno.EsFallo)
            return rolDelAlterno.Error;

        var tieneConflicto = await _conflictos.ExisteAsync(alterno, reasignacion.PostulanteId, ct);
        return reasignacion.Asignar(alterno, rolDelAlterno.Valor, tieneConflicto, _reloj.Ahora);
    }

    public async Task<Result<bool>> Handle(ConsolidarConflictoDelComite comando, CancellationToken ct)
    {
        var evaluador = new UsuarioId(comando.EvaluadorId);
        var postulante = new PersonaId(comando.PostulanteId);
        if (await _conflictos.ExisteAsync(evaluador, postulante, ct))
            return false;

        var conflicto = ConflictoDeInteres.ConsolidarDelComite(
            evaluador, postulante, comando.Causa, comando.Explicacion, comando.PostulacionId, comando.DeclaradoEn);
        if (conflicto.EsFallo)
            return conflicto.Error;

        _conflictos.Agregar(conflicto.Valor);
        return true;
    }

    /// <summary>Solo el Coordinador y la Dirección declaran aquí; el comité declara en Evaluación (HU-17).</summary>
    private static RolDelPersonal? RolDe(string rol) => rol switch
    {
        nameof(RolDelPersonal.Coordinador) => RolDelPersonal.Coordinador,
        nameof(RolDelPersonal.Direccion) => RolDelPersonal.Direccion,
        _ => null
    };
}

/// <summary>Errores de integración de los conflictos.</summary>
public static class ErroresDeIntegracionDeConflictos
{
    public static readonly Error DirectorioNoDisponible = new("Integracion.DirectorioDePersonalNoDisponible",
        "No se pudo verificar al responsable alterno en el directorio de usuarios; inténtelo más tarde.");
}

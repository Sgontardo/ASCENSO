using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Autorizacion;
using Ascenso.Administracion.Domain.Comun;
using MediatR;

namespace Ascenso.Administracion.Application.Autorizacion;

// Servicio abierto de autorización (HU-77; docs/ddd/area-7/09-servicio-de-autorizacion.md §4) para los demás
// microservicios y para los casos de uso de este.

/// <summary>Contexto de la persona para que otro servicio decida en su lado (con caché corta).</summary>
public sealed record ConsultarContextoDeAutorizacion(Guid UsuarioId, IReadOnlyList<string>? Roles)
    : IRequest<Result<ContextoDeAutorizacionDto>>, IConsulta;

/// <summary>
/// Decide una operación. Si se deniega y el dato es sensible o la operación restringida, registra
/// <c>AccesoDenegado</c> (FA-2, FA-3) y cuenta para la alerta (FA-4).
/// </summary>
public sealed record AutorizarOperacion(
    Guid UsuarioId, IReadOnlyList<string>? Roles, bool SegundoFactor, string? Permiso, Guid? ProgramaId, Guid? PersonaId,
    Guid? PropietarioId, bool Sensible, string? Servicio) : IRequest<Result<DecisionDto>>, IComando;

/// <summary>Un servicio que decidió en su lado informa la denegación (bitácora y alerta).</summary>
public sealed record RegistrarAccesoDenegado(
    Guid UsuarioId, string? Operacion, MotivoDeDenegacion Motivo, string? Servicio, Guid? ProgramaId, Guid? RecursoId)
    : IRequest<Result>, IComando;

internal sealed class CasosDeAutorizacion :
    IRequestHandler<ConsultarContextoDeAutorizacion, Result<ContextoDeAutorizacionDto>>,
    IRequestHandler<AutorizarOperacion, Result<DecisionDto>>,
    IRequestHandler<RegistrarAccesoDenegado, Result>
{
    private readonly IFuenteDeContextoDeAutorizacion _fuente;
    private readonly IAccesosDenegadosRepository _denegados;
    private readonly IReloj _reloj;

    public CasosDeAutorizacion(IFuenteDeContextoDeAutorizacion fuente, IAccesosDenegadosRepository denegados, IReloj reloj)
    {
        _fuente = fuente;
        _denegados = denegados;
        _reloj = reloj;
    }

    public async Task<Result<ContextoDeAutorizacionDto>> Handle(ConsultarContextoDeAutorizacion consulta, CancellationToken ct)
    {
        var c = await _fuente.ObtenerAsync(new UsuarioId(consulta.UsuarioId), consulta.Roles ?? Array.Empty<string>(), ct);
        return new ContextoDeAutorizacionDto(c.UsuarioId, c.Clase, c.Activo, c.Tipo, c.RequiereSegundoFactor,
            c.Permisos.Order(StringComparer.Ordinal).ToList(), c.Alcance, c.Programas.ToList(),
            c.PersonasConConflicto.ToList(), c.PostulantesComoAlterno.ToList());
    }

    public async Task<Result<DecisionDto>> Handle(AutorizarOperacion comando, CancellationToken ct)
    {
        var usuario = new UsuarioId(comando.UsuarioId);
        var contexto = await _fuente.ObtenerAsync(usuario, comando.Roles ?? Array.Empty<string>(), ct);
        var decision = ServicioDeAutorizacion.Autorizar(contexto, comando.SegundoFactor, comando.Permiso,
            new RecursoProtegido(comando.ProgramaId, comando.PersonaId, comando.PropietarioId));
        if (decision.Permitido)
            return new DecisionDto(true, null, decision.VerDatosSensibles);

        if (comando.Sensible)
        {
            var registro = await Registrar(usuario, comando.Permiso ?? "(sin permiso)", decision.Motivo!.Value, comando.Servicio,
                comando.ProgramaId, comando.PersonaId ?? comando.PropietarioId, ct);
            if (registro.EsFallo) return registro.Error;
        }
        return new DecisionDto(false, Decision.MensajeUniforme, false);
    }

    public Task<Result> Handle(RegistrarAccesoDenegado comando, CancellationToken ct) =>
        Registrar(new UsuarioId(comando.UsuarioId), comando.Operacion, comando.Motivo, comando.Servicio,
            comando.ProgramaId, comando.RecursoId, ct);

    private async Task<Result> Registrar(
        UsuarioId usuario, string? operacion, MotivoDeDenegacion motivo, string? servicio, Guid? programa, Guid? recurso,
        CancellationToken ct)
    {
        var ahora = _reloj.Ahora;
        var (previos, alerta) = await _denegados.BloquearYContarAsync(usuario, ahora - AccesoDenegadoRegistrado.Ventana, ct);
        var registro = AccesoDenegadoRegistrado.Registrar(usuario, operacion, motivo, servicio, programa, recurso, previos, alerta, ahora);
        if (registro.EsFallo) return registro.Error;
        _denegados.Agregar(registro.Valor);
        return Result.Exito();
    }
}

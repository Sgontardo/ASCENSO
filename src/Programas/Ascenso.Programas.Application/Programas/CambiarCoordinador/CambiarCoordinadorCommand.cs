using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.CambiarCoordinador;

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
public sealed record CambiarCoordinadorCommand(
    Guid ProgramaId,
    Guid NuevoCoordinadorId,
    string Justificacion) : IRequest<Result>, ICommand;

public sealed class CambiarCoordinadorHandler : IRequestHandler<CambiarCoordinadorCommand, Result>
{
    private readonly IProgramaRepository _programas;
    private readonly IUsuarioReader _usuarios;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IBitacora _bitacora;
    private readonly INotificador _notificador;
    private readonly IBandejaDeSalida _bandeja;

    public CambiarCoordinadorHandler(
        IProgramaRepository programas,
        IUsuarioReader usuarios,
        IUsuarioActual actual,
        IReloj reloj,
        IBitacora bitacora,
        INotificador notificador,
        IBandejaDeSalida bandeja)
    {
        _programas = programas;
        _usuarios = usuarios;
        _actual = actual;
        _reloj = reloj;
        _bitacora = bitacora;
        _notificador = notificador;
        _bandeja = bandeja;
    }

    public async Task<Result> Handle(CambiarCoordinadorCommand cmd, CancellationToken ct)
    {
        if (!await _usuarios.EsCoordinadorAsync(cmd.NuevoCoordinadorId, ct))
            return Result.Failure(ProgramaErrors.CoordinadorInvalido);

        var programa = await _programas.ObtenerPorIdAsync(cmd.ProgramaId, ct);
        if (programa == null)
            return Result.Failure(new Error("Programa.NoEncontrado", "El programa de becas no existe."));

        var coordinadorAnterior = programa.CoordinadorId;
        var ahora = _reloj.Ahora;

        var resultadoAsignar = programa.AsignarCoordinador(cmd.NuevoCoordinadorId, ahora);
        if (resultadoAsignar.EsFallo)
            return resultadoAsignar;

        // Si cambió efectivamente (FA-6)
        if (coordinadorAnterior != cmd.NuevoCoordinadorId)
        {
            await _bitacora.RegistrarAsync(new BitacoraEntry(
                Evento: "CoordinadorDeProgramaAsignado",
                ActorId: _actual.UsuarioId,
                ActorRol: _actual.Rol,
                FechaHora: ahora,
                AgregadoId: programa.Id,
                Justificacion: cmd.Justificacion,
                Datos: new
                {
                    CoordinadorAnterior = coordinadorAnterior,
                    CoordinadorNuevo = cmd.NuevoCoordinadorId
                }), ct);

            // Cambio técnico (design decisión 6): el evento sale del servicio por el outbox, en esta misma transacción.
            await _bandeja.EntregarEventosAsync(programa, _actual, ct);

            try
            {
                await _notificador.NotificarCoordinadorAsync(
                    cmd.NuevoCoordinadorId,
                    programa.Nombre.Valor,
                    "Ha sido asignado como nuevo Coordinador responsable del programa (HU-27).",
                    ct);
            }
            catch
            {
                // Fallo del notificador no revierte la reasignación
            }
        }

        return Result.Success();
    }
}

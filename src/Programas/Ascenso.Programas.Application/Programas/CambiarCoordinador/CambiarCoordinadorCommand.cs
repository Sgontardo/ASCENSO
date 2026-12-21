using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.CambiarCoordinador;

[RequiereTipoDeUsuario(TiposDeUsuario.Direccion)]
[RequierePermiso(PermisosDeProgramas.RegistrarProgramas)]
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
    private readonly INotificador _notificador;
    private readonly IPublisher _publisher;

    public CambiarCoordinadorHandler(
        IProgramaRepository programas,
        IUsuarioReader usuarios,
        IUsuarioActual actual,
        IReloj reloj,
        INotificador notificador,
        IPublisher publisher)
    {
        _programas = programas;
        _usuarios = usuarios;
        _actual = actual;
        _reloj = reloj;
        _notificador = notificador;
        _publisher = publisher;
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
            await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa, cmd.Justificacion, ct);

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

using Ascenso.Programas.Application.Abstractions;
using Ascenso.Programas.Application.Autorizacion;
using Ascenso.Programas.Application.Events;
using Ascenso.Programas.Application.Programas.Abstractions;
using Ascenso.Programas.Domain.Programas;
using Ascenso.Programas.Domain.Shared;
using MediatR;

namespace Ascenso.Programas.Application.Programas.Configurar;

/// <summary>
/// HU-27 pasos 7–9 (CA-27.1): el Coordinador responsable envía la configuración a aprobación.
/// </summary>
[RequiereTipoDeUsuario(TiposDeUsuario.Coordinador)]
[RequierePermiso(PermisosDeProgramas.ConfigurarProgramas)]
public sealed record EnviarConfiguracionAAprobacionCommand(Guid ProgramaId)
    : IRequest<Result>, ICommand, IOperacionDelPrograma;

/// <summary>
/// Orquesta el envío: revalida la elegibilidad (un convenio pudo vencer después de guardar) y la suma a los
/// faltantes de completitud del agregado, para responder <b>todos</b> juntos; luego el agregado cambia el estado y se
/// publica ConfiguracionDeProgramaEnviada (bitácora en la misma transacción y aviso a la Dirección).
/// </summary>
public sealed class EnviarConfiguracionAAprobacionHandler : IRequestHandler<EnviarConfiguracionAAprobacionCommand, Result>
{
    private readonly IProgramaRepository _programas;
    private readonly IUniversidadesElegiblesReader _universidades;
    private readonly IUsuarioActual _actual;
    private readonly IReloj _reloj;
    private readonly IPublisher _publisher;

    public EnviarConfiguracionAAprobacionHandler(
        IProgramaRepository programas,
        IUniversidadesElegiblesReader universidades,
        IUsuarioActual actual,
        IReloj reloj,
        IPublisher publisher)
    {
        _programas = programas;
        _universidades = universidades;
        _actual = actual;
        _reloj = reloj;
        _publisher = publisher;
    }

    public async Task<Result> Handle(EnviarConfiguracionAAprobacionCommand cmd, CancellationToken ct)
    {
        var programa = await _programas.ObtenerPorIdAsync(cmd.ProgramaId, ct);
        if (programa is null)
            return Result.Failure(ProgramaErrors.NoEncontrado);

        // Solo tiene sentido revisar faltantes si el programa todavía es editable (FA-6).
        if (programa.Estado == EstadoPrograma.EnConfiguracion)
        {
            var catalogo = ConfiguracionMapper.Vista(await _universidades.ObtenerAsync(ct));
            var noElegibles = ConfiguracionMapper.VerificarElegibilidad(
                programa.Configuracion?.Universidades ?? [], catalogo);
            var faltantes = noElegibles.Select(x => x.Faltante)
                .Concat(programa.VerificarCompletitud().Faltantes)
                .ToList();

            if (faltantes.Count > 0)
                return Result.Failure(ConfiguracionErrors.Incompleta(new ResultadoDeCompletitud(faltantes)));
        }

        var envio = programa.EnviarAAprobacion(_actual.UsuarioId, _reloj.Ahora);
        if (envio.EsFallo)
            return envio;

        // RN-03: ConfiguracionDeProgramaEnviada → bitácora (misma transacción) y aviso a la Dirección (fuera de la decisión).
        await PublicadorDeEventosDeDominio.PublicarAsync(_publisher, _actual, programa,
            "Envío de la configuración completa a aprobación de la Dirección (HU-27).", ct);

        return Result.Success();
    }
}

using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed class AgregarDesembolsoAlCalendarioHandler
    : IRequestHandler<AgregarDesembolsoAlCalendario, Result<CalendarioDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IBecasParaPagosRepository _becas;
    private readonly IBecaOtorgadaPort _respaldo;
    private readonly IConsultaDePeriodo _periodos;
    private readonly IDatosDePagoRepository _datosDePago;
    private readonly ICalendarioDesembolsosRepository _calendarios;
    private readonly IAvisosAlBecario _avisos;
    private readonly IReloj _reloj;
    private readonly IRepositorioDeSuspensiones? _bloqueo;

    public AgregarDesembolsoAlCalendarioHandler(
        IUsuarioActual usuario,
        IBecasParaPagosRepository becas,
        IBecaOtorgadaPort respaldo,
        IConsultaDePeriodo periodos,
        IDatosDePagoRepository datosDePago,
        ICalendarioDesembolsosRepository calendarios,
        IAvisosAlBecario avisos,
        IReloj reloj, IRepositorioDeSuspensiones? bloqueo = null)
    {
        _usuario = usuario;
        _becas = becas;
        _respaldo = respaldo;
        _periodos = periodos;
        _datosDePago = datosDePago;
        _calendarios = calendarios;
        _avisos = avisos;
        _reloj = reloj;
        _bloqueo = bloqueo;
    }

    public async Task<Result<CalendarioDto>> Handle(AgregarDesembolsoAlCalendario cmd, CancellationToken ct)
    {
        if (_bloqueo is not null && cmd.BecaId != Guid.Empty)
            await _bloqueo.BloquearAsync(new BecaId(cmd.BecaId), ct);
        var carga = await ProgramacionComun.CargarAsync(
            cmd.BecaId, _usuario, _becas, _respaldo, _periodos, _datosDePago, ct);
        if (carga.EsFallo)
            return Result.Fallo<CalendarioDto>(carga.Error);
        var (beca, periodo, condiciones) = carga.Valor;

        // Con tracking: xmin detecta una programación concurrente y se traduce a 409.
        var calendario = await _calendarios.ObtenerParaActualizarAsync(beca.BecaId, beca.Periodo, ct);
        if (calendario is null)
            return Result.Fallo<CalendarioDto>(
                Error.NoEncontrado("La beca no tiene calendario en el periodo; prográmelo primero."));

        var propuesta = ProgramacionComun.APropuesta(cmd.Desembolso, beca);
        if (propuesta.EsFallo)
            return Result.Fallo<CalendarioDto>(propuesta.Error);

        var p = propuesta.Valor;
        var resultado = calendario.AgregarDesembolso(
            condiciones, periodo, p.Monto, p.Fecha, p.Destinatario, _reloj.Ahora);
        if (resultado.EsFallo)
        {
            await ProgramacionComun.AvisarSiFaltanDatosDePagoAsync(resultado.Error, beca, _avisos, ct);
            return Result.Fallo<CalendarioDto>(resultado.Error);
        }

        await _calendarios.ActualizarAsync(calendario, ct);
        return Result.Exito(CalendarioMapeo.ADto(calendario));
    }
}

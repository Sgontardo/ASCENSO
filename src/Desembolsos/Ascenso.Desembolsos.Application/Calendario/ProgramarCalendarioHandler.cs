using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed class ProgramarCalendarioHandler : IRequestHandler<ProgramarCalendario, Result<CalendarioDto>>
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

    public ProgramarCalendarioHandler(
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

    public async Task<Result<CalendarioDto>> Handle(ProgramarCalendario cmd, CancellationToken ct)
    {
        if (_bloqueo is not null && cmd.BecaId != Guid.Empty)
            await _bloqueo.BloquearAsync(new BecaId(cmd.BecaId), ct);
        var carga = await ProgramacionComun.CargarAsync(
            cmd.BecaId, _usuario, _becas, _respaldo, _periodos, _datosDePago, ct);
        if (carga.EsFallo)
            return Result.Fallo<CalendarioDto>(carga.Error);
        var (beca, periodo, condiciones) = carga.Valor;

        if (!Enum.IsDefined(cmd.Modalidad))
            return Result.Fallo<CalendarioDto>(Error.Validacion("La modalidad de pago no es válida."));

        if (await _calendarios.ExisteAsync(beca.BecaId, beca.Periodo, ct))
            return Result.Fallo<CalendarioDto>(CalendarioErrors.YaProgramado);

        var propuestas = new List<DesembolsoPropuesto>();
        foreach (var solicitado in cmd.Desembolsos ?? Array.Empty<DesembolsoSolicitado>())
        {
            var propuesta = ProgramacionComun.APropuesta(solicitado, beca);
            if (propuesta.EsFallo)
                return Result.Fallo<CalendarioDto>(propuesta.Error);
            propuestas.Add(propuesta.Valor);
        }

        var aprobado = MontoAprobado.Crear(beca.MontoAprobadoDelPeriodo, beca.Periodo);
        if (aprobado.EsFallo)
            return Result.Fallo<CalendarioDto>(aprobado.Error);

        var calendario = CalendarioDeDesembolsos.Programar(
            condiciones, aprobado.Valor, periodo, cmd.Modalidad, propuestas, _reloj.Ahora);
        if (calendario.EsFallo)
        {
            await ProgramacionComun.AvisarSiFaltanDatosDePagoAsync(calendario.Error, beca, _avisos, ct);
            return Result.Fallo<CalendarioDto>(calendario.Error);
        }

        await _calendarios.AgregarAsync(calendario.Valor, ct);
        return Result.Exito(CalendarioMapeo.ADto(calendario.Valor));
    }
}

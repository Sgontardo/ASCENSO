using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Calendario;

public sealed class ProponerCalendarioHandler : IRequestHandler<ProponerCalendario, Result<PropuestaDeCalendarioDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly IBecasParaPagosRepository _becas;
    private readonly IBecaOtorgadaPort _respaldo;
    private readonly IConsultaDePeriodo _periodos;
    private readonly IDatosDePagoRepository _datosDePago;
    private readonly PlanificadorDeCalendario _planificador;

    public ProponerCalendarioHandler(
        IUsuarioActual usuario,
        IBecasParaPagosRepository becas,
        IBecaOtorgadaPort respaldo,
        IConsultaDePeriodo periodos,
        IDatosDePagoRepository datosDePago,
        PlanificadorDeCalendario planificador)
    {
        _usuario = usuario;
        _becas = becas;
        _respaldo = respaldo;
        _periodos = periodos;
        _datosDePago = datosDePago;
        _planificador = planificador;
    }

    public async Task<Result<PropuestaDeCalendarioDto>> Handle(ProponerCalendario consulta, CancellationToken ct)
    {
        var carga = await ProgramacionComun.CargarAsync(
            consulta.BecaId, _usuario, _becas, _respaldo, _periodos, _datosDePago, ct);
        if (carga.EsFallo)
            return Result.Fallo<PropuestaDeCalendarioDto>(carga.Error);
        var (beca, periodo, _) = carga.Valor;

        if (!Enum.IsDefined(consulta.Modalidad))
            return Error.Validacion("La modalidad de pago no es válida.");

        var aprobado = MontoAprobado.Crear(beca.MontoAprobadoDelPeriodo, beca.Periodo);
        if (aprobado.EsFallo)
            return Result.Fallo<PropuestaDeCalendarioDto>(aprobado.Error);

        var propuesta = _planificador.Proponer(
            consulta.Modalidad, aprobado.Valor, periodo, new DestinosDePago(beca.BecarioId, beca.UniversidadId));
        if (propuesta.EsFallo)
            return Result.Fallo<PropuestaDeCalendarioDto>(propuesta.Error);

        return Result.Exito(new PropuestaDeCalendarioDto(
            beca.BecaId.Valor, beca.Periodo.Codigo, consulta.Modalidad.ToString(),
            beca.MontoAprobadoDelPeriodo.Monto, beca.MontoAprobadoDelPeriodo.Moneda,
            propuesta.Valor.Select(p => new DesembolsoPropuestoDto(
                p.Monto.Monto, p.Monto.Moneda, p.Fecha, p.Destinatario.Tipo.ToString())).ToList()));
    }
}

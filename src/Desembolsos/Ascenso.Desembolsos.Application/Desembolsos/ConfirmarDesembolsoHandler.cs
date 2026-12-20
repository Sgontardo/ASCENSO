using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>
/// HU-43 paso 2. Orden (design.md, decisión 2): OTP → consulta a Seguimiento → carga del calendario con bloqueo de fila
/// → ConfirmarPago → guardado. La transacción la abre TransaccionBehavior; el handler solo orquesta.
/// </summary>
public sealed class ConfirmarDesembolsoHandler
    : IRequestHandler<ConfirmarDesembolso, Result<ConfirmacionDeDesembolsoDto>>
{
    private readonly IUsuarioActual _usuario;
    private readonly ICalendarioPorDesembolsoRepository _porDesembolso;
    private readonly ICalendarioDesembolsosRepository _calendarios;
    private readonly IServicioOtp _otp;
    private readonly IRegistroDeSeguridad _registroSeguridad;
    private readonly IConsultaEstadoBeca _becas;
    private readonly IDatosDePagoRepository _datosDePago;
    private readonly IDatosDePagoDelConvenioPort _convenios;
    private readonly IReloj _reloj;
    private readonly TimeZoneInfo _zona;

    public ConfirmarDesembolsoHandler(
        IUsuarioActual usuario,
        ICalendarioPorDesembolsoRepository porDesembolso,
        ICalendarioDesembolsosRepository calendarios,
        IServicioOtp otp,
        IRegistroDeSeguridad registroSeguridad,
        IConsultaEstadoBeca becas,
        IDatosDePagoRepository datosDePago,
        IDatosDePagoDelConvenioPort convenios,
        IReloj reloj, TimeZoneInfo? zona = null)
    {
        _usuario = usuario;
        _porDesembolso = porDesembolso;
        _calendarios = calendarios;
        _otp = otp;
        _registroSeguridad = registroSeguridad;
        _becas = becas;
        _datosDePago = datosDePago;
        _convenios = convenios;
        _reloj = reloj;
        _zona = zona ?? TimeZoneInfo.Utc;
    }

    public async Task<Result<ConfirmacionDeDesembolsoDto>> Handle(ConfirmarDesembolso cmd, CancellationToken ct)
    {
        var acceso = ConfirmacionMapeo.AutorizarAdministradorFinanciero(_usuario);
        if (acceso.EsFallo)
            return Fallo(acceso.Error);

        var desembolsoId = new DesembolsoId(cmd.DesembolsoId);

        // Lectura sin bloqueo: solo para saber de qué beca y becario es el desembolso antes de pedir el OTP.
        var vista = await _porDesembolso.ObtenerPorDesembolsoAsync(desembolsoId, ct);
        if (vista is null)
            return Fallo(Error.NoEncontrado("El desembolso no existe."));

        var pago = ConfirmacionMapeo.ConstruirPago(cmd, vista.MontoAprobadoDelPeriodo.Moneda);
        if (pago.EsFallo)
            return Fallo(pago.Error);

        // La confirmación definitiva vuelve a validar bajo bloqueo por si el calendario cambió.
        var validacion = vista.ValidarConfirmacion(desembolsoId, pago.Valor, cmd.ConfirmaPagoParcial, _reloj.Ahora, _zona);
        if (validacion.EsFallo)
            return Fallo(validacion.Error);

        // CA-41.6: datos de pago vigentes AL CONFIRMAR, del mismo destinatario que viaja en DesembolsoPagado.
        // Se resuelven antes del OTP para no gastar un código en un pago que no tiene a dónde ir.
        var cuenta = await ResolverCuentaDestinoAsync(pago.Valor.Destinatario, ct);
        if (cuenta.EsFallo)
            return Fallo(cuenta.Error);

        // 1. OTP primero: los intentos fallidos se registran aparte (IRegistroDeSeguridad).
        var huella = HuellaDeConfirmacionDePago.Calcular(desembolsoId, pago.Valor, cmd.ConfirmaPagoParcial);
        var comprobante = await _otp.ValidarAsync(
            _usuario.UsuarioId.Valor, OperacionesSensibles.ConfirmarDesembolso, huella, cmd.Codigo.Trim(), ct);
        if (comprobante.EsFallo)
        {
            if (comprobante.Error.Codigo != OtpErrors.CodigoServicioNoDisponible)
            {
                await _registroSeguridad.RegistrarVerificacionFallidaAsync(
                    vista.BecarioId, _usuario.UsuarioId, RolesDeAscenso.AdministradorFinanciero,
                    comprobante.Error.Codigo, ct);
            }
            return Fallo(comprobante.Error);
        }

        // 2. Estado de la beca en Seguimiento, lo más tarde posible; cualquier fallo rechaza el pago (fail-closed).
        var estado = await ConsultarEstadoDeLaBecaAsync(vista.BecaId, ct);
        if (estado.EsFallo)
            return Fallo(CalendarioErrors.EstadoDeBecaNoVerificable);

        // 3. Calendario con bloqueo de fila: serializa confirmaciones simultáneas (INV-CAL-06).
        var calendario = await _porDesembolso.ObtenerPorDesembolsoConBloqueoAsync(desembolsoId, ct);
        if (calendario is null)
            return Fallo(Error.NoEncontrado("El desembolso no existe."));

        var confirmacion = calendario.ConfirmarPago(
            desembolsoId, pago.Valor.ConCuentaDestino(cuenta.Valor), estado.Valor, comprobante.Valor,
            cmd.ConfirmaPagoParcial, _usuario.UsuarioId, _reloj.Ahora, _zona);
        if (confirmacion.EsFallo)
            return Fallo(confirmacion.Error);

        // 4. DesembolsoPagado sale por outbox y a bitácora al confirmar la transacción.
        await _calendarios.ActualizarAsync(calendario, ct);

        return Result.Exito(new ConfirmacionDeDesembolsoDto(
            ConfirmacionMapeo.ADto(confirmacion.Valor.Pagado),
            confirmacion.Valor.Diferencia is { } diferencia ? ConfirmacionMapeo.ADto(diferencia) : null));
    }

    private async Task<Result<EstadoBecaParaPagos>> ConsultarEstadoDeLaBecaAsync(BecaId becaId, CancellationToken ct)
    {
        try
        {
            return await _becas.EstadoParaPagosAsync(becaId, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            return Result.Fallo<EstadoBecaParaPagos>(CalendarioErrors.EstadoDeBecaNoVerificable);
        }
    }

    /// <summary>Solo la cuenta enmascarada: el número completo nunca sale de su dueño.</summary>
    private async Task<Result<string>> ResolverCuentaDestinoAsync(Destinatario destinatario, CancellationToken ct)
    {
        if (destinatario.EsUniversidadAliada)
        {
            var convenio = await _convenios.ObtenerAsync(new UniversidadId(destinatario.Id), ct);
            return convenio.EsFallo
                ? Result.Fallo<string>(convenio.Error)
                : Result.Exito(convenio.Valor.CuentaEnmascarada);
        }

        var datos = await _datosDePago.ObtenerPorBecarioAsync(new BecarioId(destinatario.Id), ct);
        return datos is null
            ? Result.Fallo<string>(CalendarioErrors.SinDatosDePago)
            : Result.Exito(datos.Datos.Enmascarado());
    }

    private static Result<ConfirmacionDeDesembolsoDto> Fallo(Error error) =>
        Result.Fallo<ConfirmacionDeDesembolsoDto>(error);
}
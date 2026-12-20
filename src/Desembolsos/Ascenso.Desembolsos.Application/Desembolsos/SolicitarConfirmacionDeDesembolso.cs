using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;
using FluentValidation;
using MediatR;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>
/// Paso 1 de HU-43: valida los datos del pago (FA-1 a FA-3) y envía el código de un solo uso ligado a ellos.
/// No implementa IComandoBase porque no abre transacción de negocio (solo escribe en bitácora si emite).
/// </summary>
public sealed record SolicitarConfirmacionDeDesembolso(
    Guid DesembolsoId,
    DateOnly? FechaDePago,
    decimal? Monto,
    string? Moneda,
    string? Metodo,
    string? Referencia,
    string? DestinatarioTipo,
    Guid? DestinatarioId,
    bool ConfirmaPagoParcial) : IRequest<Result<EmisionDeOtp>>, IDatosDelPagoEntrada;

public sealed class SolicitarConfirmacionDeDesembolsoValidator : AbstractValidator<SolicitarConfirmacionDeDesembolso>
{
    public SolicitarConfirmacionDeDesembolsoValidator() => Include(new DatosDelPagoEntradaValidator());
}

public sealed class SolicitarConfirmacionDeDesembolsoHandler
    : IRequestHandler<SolicitarConfirmacionDeDesembolso, Result<EmisionDeOtp>>
{
    private readonly IUsuarioActual _usuario;
    private readonly ICalendarioPorDesembolsoRepository _calendarios;
    private readonly IServicioOtp _otp;
    private readonly IRegistroDeSeguridad _registroSeguridad;
    private readonly IReloj _reloj;
    private readonly TimeZoneInfo _zona;

    public SolicitarConfirmacionDeDesembolsoHandler(
        IUsuarioActual usuario,
        ICalendarioPorDesembolsoRepository calendarios,
        IServicioOtp otp,
        IRegistroDeSeguridad registroSeguridad,
        IReloj reloj, TimeZoneInfo? zona = null)
    {
        _usuario = usuario;
        _calendarios = calendarios;
        _otp = otp;
        _registroSeguridad = registroSeguridad;
        _reloj = reloj;
        _zona = zona ?? TimeZoneInfo.Utc;
    }

    public async Task<Result<EmisionDeOtp>> Handle(SolicitarConfirmacionDeDesembolso cmd, CancellationToken ct)
    {
        var acceso = ConfirmacionMapeo.AutorizarAdministradorFinanciero(_usuario);
        if (acceso.EsFallo)
            return Result.Fallo<EmisionDeOtp>(acceso.Error);

        var desembolsoId = new DesembolsoId(cmd.DesembolsoId);
        var calendario = await _calendarios.ObtenerPorDesembolsoAsync(desembolsoId, ct);
        if (calendario is null)
            return Result.Fallo<EmisionDeOtp>(Error.NoEncontrado("El desembolso no existe."));

        var pago = ConfirmacionMapeo.ConstruirPago(cmd, calendario.MontoAprobadoDelPeriodo.Moneda);
        if (pago.EsFallo)
            return Result.Fallo<EmisionDeOtp>(pago.Error);

        // Valida antes de enviar el código: un código nunca se emite para datos que se van a rechazar.
        var validacion = calendario.ValidarConfirmacion(desembolsoId, pago.Valor, cmd.ConfirmaPagoParcial, _reloj.Ahora, _zona);
        if (validacion.EsFallo)
            return Result.Fallo<EmisionDeOtp>(validacion.Error);

        var huella = HuellaDeConfirmacionDePago.Calcular(desembolsoId, pago.Valor, cmd.ConfirmaPagoParcial);
        var emision = await _otp.EmitirAsync(
            _usuario.UsuarioId.Valor, OperacionesSensibles.ConfirmarDesembolso, huella, ct);
        if (emision.EsFallo)
            return emision;

        await _registroSeguridad.RegistrarCodigoEnviadoAsync(
            calendario.BecarioId, _usuario.UsuarioId, RolesDeAscenso.AdministradorFinanciero,
            OperacionesSensibles.ConfirmarDesembolso, ct);

        return emision;
    }
}
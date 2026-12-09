using Ascenso.Administracion.Application.Abstracciones;
using Ascenso.Administracion.Domain.Comun;
using Ascenso.Administracion.Domain.Verificacion;
using FluentValidation;
using MediatR;

namespace Ascenso.Administracion.Application.Verificacion;

// Código de verificación de operaciones sensibles, pedido por Desembolsos (HU-41 datos de pago, HU-43 confirmar un
// desembolso). Contrato: src/Desembolsos/.../Seguridad/ServicioOtpIdentidad.cs.

/// <summary>Emite un código para la persona, la operación y la huella de los datos, y se lo envía por correo.</summary>
public sealed record EmitirCodigoDeVerificacion(Guid ActorId, string? Operacion, string? Huella)
    : IRequest<Result<CodigoEmitidoDto>>, IComando;

/// <summary>
/// Compara el código. El rechazo no es un fallo del comando: el intento fallido debe quedar guardado, así que el
/// resultado viaja como valor y la API lo traduce a 422 con el código estable.
/// </summary>
public sealed record ValidarCodigoDeVerificacion(Guid ActorId, string? Operacion, string? Huella, string? Codigo)
    : IRequest<Result<ResultadoDeVerificacion>>, IComando;

internal sealed class ValidadorDeEmision : AbstractValidator<EmitirCodigoDeVerificacion>
{
    public ValidadorDeEmision()
    {
        RuleFor(c => c.ActorId).NotEmpty().WithMessage(VerificacionErrors.ActorRequerido.Descripcion);
        RuleFor(c => c.Operacion).NotEmpty().MaximumLength(CodigoDeVerificacion.LongitudMaximaDeOperacion)
            .WithMessage(VerificacionErrors.OperacionInvalida.Descripcion);
        RuleFor(c => c.Huella).NotEmpty().MaximumLength(CodigoDeVerificacion.LongitudMaximaDeHuella)
            .WithMessage(VerificacionErrors.HuellaInvalida.Descripcion);
    }
}

internal sealed class ValidadorDeValidacion : AbstractValidator<ValidarCodigoDeVerificacion>
{
    public ValidadorDeValidacion()
    {
        RuleFor(c => c.ActorId).NotEmpty().WithMessage(VerificacionErrors.ActorRequerido.Descripcion);
        RuleFor(c => c.Operacion).NotEmpty().MaximumLength(CodigoDeVerificacion.LongitudMaximaDeOperacion)
            .WithMessage(VerificacionErrors.OperacionInvalida.Descripcion);
        RuleFor(c => c.Huella).NotEmpty().MaximumLength(CodigoDeVerificacion.LongitudMaximaDeHuella)
            .WithMessage(VerificacionErrors.HuellaInvalida.Descripcion);
    }
}

internal sealed class ManejadoresDeVerificacion :
    IRequestHandler<EmitirCodigoDeVerificacion, Result<CodigoEmitidoDto>>,
    IRequestHandler<ValidarCodigoDeVerificacion, Result<ResultadoDeVerificacion>>
{
    /// <summary>Como máximo 5 códigos por persona cada 15 minutos: frena el envío masivo de correos.</summary>
    public const int MaximoDeEmisiones = 5;
    public static readonly TimeSpan VentanaDeEmisiones = TimeSpan.FromMinutes(15);

    private readonly ICodigosDeVerificacionRepository _codigos;
    private readonly IDirectorioDeCuentas _cuentas;
    private readonly IEnvioDeCodigo _envio;
    private readonly IReloj _reloj;

    public ManejadoresDeVerificacion(
        ICodigosDeVerificacionRepository codigos, IDirectorioDeCuentas cuentas, IEnvioDeCodigo envio, IReloj reloj)
    {
        _codigos = codigos;
        _cuentas = cuentas;
        _envio = envio;
        _reloj = reloj;
    }

    public async Task<Result<CodigoEmitidoDto>> Handle(EmitirCodigoDeVerificacion comando, CancellationToken ct)
    {
        var actor = new UsuarioId(comando.ActorId);
        var ahora = _reloj.Ahora;
        if (await _codigos.EmitidosDesdeAsync(actor, ahora - VentanaDeEmisiones, ct) >= MaximoDeEmisiones)
            return VerificacionErrors.DemasiadasSolicitudes;

        var correo = await _cuentas.CorreoDeAsync(actor, ct);
        if (correo.EsFallo)
            return correo.Error;
        if (string.IsNullOrWhiteSpace(correo.Valor))
            return VerificacionErrors.SinCorreo;

        var emision = CodigoDeVerificacion.Emitir(actor, comando.Operacion, comando.Huella, ahora);
        if (emision.EsFallo)
            return emision.Error;
        var (codigo, enClaro) = emision.Valor;

        foreach (var anterior in await _codigos.VigentesAsync(actor, codigo.Operacion, codigo.Huella, ct))
            anterior.Reemplazar();
        _codigos.Agregar(codigo);

        // Se envía antes de confirmar: si el correo falla, el comando falla y no queda un código que nadie recibió.
        var envio = await _envio.EnviarAsync(correo.Valor, enClaro, codigo.Operacion, codigo.VenceEn, ct);
        return envio.EsFallo ? envio.Error : new CodigoEmitidoDto(codigo.VenceEn);
    }

    public async Task<Result<ResultadoDeVerificacion>> Handle(ValidarCodigoDeVerificacion comando, CancellationToken ct)
    {
        var codigo = await _codigos.UltimoAsync(new UsuarioId(comando.ActorId), comando.Operacion!, comando.Huella!, ct);
        return codigo is null
            ? ResultadoDeVerificacion.Rechazado(VerificacionErrors.CodigoNoSolicitado)
            : codigo.Verificar(comando.Codigo, _reloj.Ahora);
    }
}

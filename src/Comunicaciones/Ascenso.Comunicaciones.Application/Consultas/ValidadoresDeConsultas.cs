using Ascenso.Comunicaciones.Domain.Comun;
using Ascenso.Comunicaciones.Domain.Consultas;
using FluentValidation;

namespace Ascenso.Comunicaciones.Application.Consultas;

// Validación de forma de los comandos de consultas (HU-65 / HU-66) en el aspecto ValidacionBehavior. Cada regla
// responde con el mismo código y mensaje del error del dominio; el agregado conserva sus invariantes.

internal static class ReglasDeConsultas
{
    public static IRuleBuilderOptions<T, string?> TextoDeMensaje<T>(this IRuleBuilder<T, string?> regla) => regla
        .Must(t => !string.IsNullOrWhiteSpace(t))
        .WithErrorCode(ConsultasErrors.MensajeVacio.Codigo).WithMessage(ConsultasErrors.MensajeVacio.Descripcion)
        .Must(t => (t?.Trim().Length ?? 0) <= MensajeDeConsulta.LongitudMaxima)
        .WithErrorCode(ConsultasErrors.MensajeMuyLargo.Codigo).WithMessage(ConsultasErrors.MensajeMuyLargo.Descripcion);

    public static IRuleBuilderOptions<T, Guid> ConsultaIndicada<T>(this IRuleBuilder<T, Guid> regla) => regla
        .NotEmpty().WithErrorCode(ConsultasErrors.NoEncontrada.Codigo).WithMessage(ConsultasErrors.NoEncontrada.Descripcion);
}

internal sealed class ValidadorDeApertura : AbstractValidator<AbrirConsulta>
{
    public ValidadorDeApertura()
    {
        RuleFor(c => c.TipoDeExpediente)
            .Must(t => Enum.TryParse<TipoDeExpediente>(t, ignoreCase: true, out var tipo) && Enum.IsDefined(tipo))
            .WithErrorCode(ConsultasErrors.TipoDeExpedienteInvalido.Codigo)
            .WithMessage(ConsultasErrors.TipoDeExpedienteInvalido.Descripcion);
        RuleFor(c => c.ExpedienteId).NotEmpty()
            .WithErrorCode(ConsultasErrors.ExpedienteNoEncontrado.Codigo)
            .WithMessage(ConsultasErrors.ExpedienteNoEncontrado.Descripcion);
        RuleFor(c => c.Asunto)
            .Must(a => (a?.Trim().Length ?? 0) is >= Consulta.LongitudMinimaDelAsunto and <= Consulta.LongitudMaximaDelAsunto)
            .WithErrorCode(ConsultasErrors.AsuntoInvalido.Codigo).WithMessage(ConsultasErrors.AsuntoInvalido.Descripcion);
        RuleFor(c => c.Texto).TextoDeMensaje();
    }
}

internal sealed class ValidadorDeMensajeDelSolicitante : AbstractValidator<EscribirEnConsulta>
{
    public ValidadorDeMensajeDelSolicitante()
    {
        RuleFor(c => c.ConsultaId).ConsultaIndicada();
        RuleFor(c => c.Texto).TextoDeMensaje();
    }
}

internal sealed class ValidadorDeRespuesta : AbstractValidator<ResponderConsulta>
{
    public ValidadorDeRespuesta()
    {
        RuleFor(c => c.ConsultaId).ConsultaIndicada();
        RuleFor(c => c.Texto).TextoDeMensaje();
    }
}

internal sealed class ValidadorDeDerivacion : AbstractValidator<DerivarConsulta>
{
    public ValidadorDeDerivacion()
    {
        RuleFor(c => c.ConsultaId).ConsultaIndicada();
        RuleFor(c => c.Rol).Equal(Consulta.RolAdministradorFinanciero)
            .WithErrorCode(ConsultasErrors.DerivacionInvalida.Codigo).WithMessage(ConsultasErrors.DerivacionInvalida.Descripcion);
    }
}

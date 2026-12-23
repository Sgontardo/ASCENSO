using FluentValidation;

namespace Ascenso.Reporteria.Application.Consentimientos;

// Validación de forma del consentimiento de presentación (HU-67). Qué datos se pueden autorizar y el largo del
// testimonio son reglas del agregado ConsentimientoDePresentacion.

internal sealed class ValidadorDeOtorgamiento : AbstractValidator<OtorgarConsentimiento>
{
    public ValidadorDeOtorgamiento()
    {
        RuleFor(c => c.BecaId).NotEmpty().WithMessage("Indique la beca.");
        RuleFor(c => c.Datos).NotNull().WithMessage("Indique qué datos autoriza a presentar.");
    }
}

internal sealed class ValidadorDeRetiro : AbstractValidator<RetirarConsentimiento>
{
    public ValidadorDeRetiro() => RuleFor(c => c.BecaId).NotEmpty().WithMessage("Indique la beca.");
}

internal sealed class ValidadorDeMiConsentimiento : AbstractValidator<VerMiConsentimiento>
{
    public ValidadorDeMiConsentimiento() => RuleFor(c => c.BecaId).NotEmpty().WithMessage("Indique la beca.");
}

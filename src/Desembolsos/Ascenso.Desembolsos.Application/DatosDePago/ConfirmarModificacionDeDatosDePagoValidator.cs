using FluentValidation;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public sealed class ConfirmarModificacionDeDatosDePagoValidator : AbstractValidator<ConfirmarModificacionDeDatosDePago>
{
    public ConfirmarModificacionDeDatosDePagoValidator()
    {
        When(x => x.ComoFinanzas, () =>
            RuleFor(x => x.BecarioIdObjetivo).NotEmpty().WithName("becario"));

        Include(new DatosBancariosEntradaValidator());
        RuleFor(x => x.Codigo).NotEmpty().WithName("código de verificación");
    }
}

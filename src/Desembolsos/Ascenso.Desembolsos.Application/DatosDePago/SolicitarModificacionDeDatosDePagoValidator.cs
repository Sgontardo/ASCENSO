using FluentValidation;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public sealed class SolicitarModificacionDeDatosDePagoValidator : AbstractValidator<SolicitarModificacionDeDatosDePago>
{
    public SolicitarModificacionDeDatosDePagoValidator()
    {
        When(x => x.ComoFinanzas, () =>
            RuleFor(x => x.BecarioIdObjetivo).NotEmpty().WithName("becario"));

        Include(new DatosBancariosEntradaValidator());
    }
}

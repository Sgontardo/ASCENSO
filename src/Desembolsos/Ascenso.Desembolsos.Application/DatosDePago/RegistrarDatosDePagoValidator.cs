using FluentValidation;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public sealed class RegistrarDatosDePagoValidator : AbstractValidator<RegistrarDatosDePago>
{
    public RegistrarDatosDePagoValidator()
    {
        RuleFor(x => x.BecaId).NotEmpty().WithName("beca");
        Include(new DatosBancariosEntradaValidator());
    }
}

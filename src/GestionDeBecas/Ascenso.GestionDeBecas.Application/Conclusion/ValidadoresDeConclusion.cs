using FluentValidation;
using Ascenso.GestionDeBecas.Application.Abstracciones;

namespace Ascenso.GestionDeBecas.Application.Conclusion;

public sealed class AutorizarSolicitudTardiaValidator : AbstractValidator<AutorizarSolicitudTardia>
{
    public AutorizarSolicitudTardiaValidator(IReloj reloj)
    {
        RuleFor(x => x).Must(x => x.BecaId != Guid.Empty && x.Plazo > reloj.Ahora && !string.IsNullOrWhiteSpace(x.Justificacion))
            .WithMessage("Indique beca, plazo futuro y justificación.");
    }
}

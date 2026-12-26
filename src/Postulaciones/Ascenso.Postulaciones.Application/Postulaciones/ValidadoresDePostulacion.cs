using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulaciones;

public sealed class EnviarPostulacionCommandValidator : AbstractValidator<EnviarPostulacionCommand>
{
    public EnviarPostulacionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("La identificación de la postulación es obligatoria.");
    }
}

public sealed class RetirarPostulacionCommandValidator : AbstractValidator<RetirarPostulacionCommand>
{
    public RetirarPostulacionCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("La identificación de la postulación es obligatoria.");
        // El estado esperado y el motivo se validan después de comprobar la titularidad
        // y el estado actual bajo bloqueo, para conservar la prioridad de los errores.
    }
}

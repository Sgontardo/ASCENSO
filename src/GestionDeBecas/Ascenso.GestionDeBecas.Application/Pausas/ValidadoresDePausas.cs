using FluentValidation;

namespace Ascenso.GestionDeBecas.Application.Pausas;

public sealed class SolicitarPausaValidator : AbstractValidator<SolicitarPausa>
{
    public SolicitarPausaValidator()
    {
        RuleFor(x => x).Must(x => x.Archivo.Valida())
            .WithMessage("Adjunte un justificante PDF, JPEG o PNG de hasta 10 MiB.");
    }
}

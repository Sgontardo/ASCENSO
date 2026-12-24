using FluentValidation;

namespace Ascenso.GestionDeBecas.Application.CicloDeVida;

public sealed class SuspenderBecaValidator : AbstractValidator<SuspenderBeca>
{
    public SuspenderBecaValidator()
    {
        RuleFor(x => x).Must(x => x.CoordinadorId == Guid.Empty || x.BecaId != Guid.Empty)
            .WithMessage("El identificador de la beca es obligatorio.");
    }
}

public sealed class PosponerRevisionDeSuspensionValidator : AbstractValidator<PosponerRevisionDeSuspension>
{
    public PosponerRevisionDeSuspensionValidator()
    {
        RuleFor(x => x).Must(x => x.CoordinadorId == Guid.Empty || x.BecaId != Guid.Empty)
            .WithMessage("El identificador de la beca es obligatorio.");
    }
}

public sealed class ReactivarBecaValidator : AbstractValidator<ReactivarBeca>
{
    public ReactivarBecaValidator()
    {
        RuleFor(x => x).Must(x => x.CoordinadorId == Guid.Empty || (x.BecaId != Guid.Empty && (x.OrigenVerificacion == "Proveedor" ||
                x.OrigenVerificacion == "Constancia" && !string.IsNullOrWhiteSpace(x.ReferenciaConstancia))))
            .WithMessage("Indique beca, origen de verificación y, si aplica, referencia de constancia.");
    }
}

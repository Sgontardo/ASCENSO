using FluentValidation;

namespace Ascenso.GestionDeBecas.Application.Consultas;

public sealed class ObtenerRenovacionesDelTitularValidator : AbstractValidator<ObtenerRenovacionesDelTitular>
{
    public ObtenerRenovacionesDelTitularValidator()
    {
        RuleFor(x => x).Must(x => x.BecaId != Guid.Empty && x.Titular != Guid.Empty)
            .WithMessage("El identificador de beca y el titular son obligatorios.");
    }
}

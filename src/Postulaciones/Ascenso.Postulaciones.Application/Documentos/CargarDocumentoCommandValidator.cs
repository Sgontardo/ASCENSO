using FluentValidation;

namespace Ascenso.Postulaciones.Application.Documentos;

public sealed class CargarDocumentoCommandValidator : AbstractValidator<CargarDocumentoCommand>
{
    public CargarDocumentoCommandValidator()
    {
        RuleFor(x => x.Id).NotEmpty().WithMessage("La identificación de la postulación es obligatoria.");
        RuleFor(x => x.Tipo).NotEmpty().WithMessage("El tipo de documento es obligatorio.");
        RuleFor(x => x.Flujo).NotNull().WithMessage("El archivo es obligatorio.");
        // La política de subsanación y la firma, formato y tamaño del archivo
        // se comprueban en el caso de uso, después de verificar el alcance.
    }
}

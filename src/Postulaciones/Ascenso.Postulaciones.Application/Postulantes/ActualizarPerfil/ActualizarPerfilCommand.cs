using Ascenso.Postulaciones.Application.Abstracciones;
using FluentValidation;

namespace Ascenso.Postulaciones.Application.Postulantes.ActualizarPerfil;

public sealed record ActualizarPerfilCommand(
    string TipoIdentificacion,
    string NumeroIdentificacion,
    string Correo,
    string Telefono,
    string Direccion,
    Guid UniversidadId,
    Guid CarreraId,
    string CondicionAcademica,
    decimal? IngresoFamiliar,
    int? Integrantes) : IComando<PerfilDto>;

public sealed class ActualizarPerfilCommandValidator : AbstractValidator<ActualizarPerfilCommand>
{
    public ActualizarPerfilCommandValidator()
    {
        RuleFor(x => x.TipoIdentificacion)
            .NotEmpty().WithMessage("El tipo de identificación es obligatorio.")
            .Must(t => t is "V" or "E" or "P" or "v" or "e" or "p")
            .WithMessage("El tipo de identificación debe ser V, E o P.");

        RuleFor(x => x.NumeroIdentificacion)
            .NotEmpty().WithMessage("El número de identificación es obligatorio.");

        RuleFor(x => x.Correo)
            .NotEmpty().WithMessage("El correo electrónico es obligatorio.")
            .EmailAddress().WithMessage("El correo electrónico no tiene un formato válido.");

        RuleFor(x => x.Telefono)
            .NotEmpty().WithMessage("El teléfono es obligatorio.");

        RuleFor(x => x.Direccion)
            .NotEmpty().WithMessage("La dirección es obligatoria.");

        RuleFor(x => x.UniversidadId)
            .NotEmpty().WithMessage("La universidad es obligatoria.");

        RuleFor(x => x.CarreraId)
            .NotEmpty().WithMessage("La carrera es obligatoria.");

        RuleFor(x => x.CondicionAcademica)
            .NotEmpty().WithMessage("La condición académica es obligatoria.")
            .Must(c => string.Equals(c, "Matriculado", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(c, "Admitido", StringComparison.OrdinalIgnoreCase))
            .WithMessage("La condición académica debe ser Matriculado o Admitido.");

        RuleFor(x => x.IngresoFamiliar)
            .NotNull().WithMessage("El ingreso familiar es obligatorio.");
        RuleFor(x => x.IngresoFamiliar)
            .GreaterThanOrEqualTo(0m).When(x => x.IngresoFamiliar.HasValue)
            .WithMessage("El ingreso familiar debe ser mayor o igual a cero.");

        RuleFor(x => x.Integrantes)
            .NotNull().WithMessage("La composición familiar es obligatoria.");
        RuleFor(x => x.Integrantes)
            .GreaterThanOrEqualTo(1).When(x => x.Integrantes.HasValue)
            .WithMessage("La composición familiar debe tener al menos un integrante.");
    }
}

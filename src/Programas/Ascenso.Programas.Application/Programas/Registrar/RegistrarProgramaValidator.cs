using FluentValidation;

namespace Ascenso.Programas.Application.Programas.Registrar;

/// <summary>
/// Validador de FluentValidation para el comando de registro (2.2.3, proposal.md §4.2).
/// Valida formato, campos obligatorios, longitudes y acumula todos los errores detectados.
/// </summary>
public sealed class RegistrarProgramaValidator : AbstractValidator<RegistrarProgramaCommand>
{
    public RegistrarProgramaValidator()
    {
        RuleFor(c => c.Nombre)
            .Cascade(CascadeMode.Continue)
            .NotEmpty().WithMessage("El nombre del programa es obligatorio.")
            .Length(3, 120).WithMessage("El nombre debe tener entre 3 y 120 caracteres.")
            .Must(n => n == null || (n == n.Trim())).WithMessage("El nombre no debe contener espacios al inicio ni al final.");

        When(c => c.Descripcion != null, () =>
        {
            RuleFor(c => c.Descripcion!)
                .MaximumLength(1000).WithMessage("La descripción no puede exceder 1.000 caracteres.");
        });

        RuleFor(c => c.PeriodoInicioId)
            .NotEmpty().WithMessage("El periodo académico de inicio es obligatorio.");

        RuleFor(c => c.Cupo)
            .GreaterThan(0).WithMessage("El cupo debe ser un entero mayor que cero.");

        RuleFor(c => c.DuracionPeriodos)
            .GreaterThan(0).WithMessage("La duración debe ser mayor que cero periodos.");

        RuleFor(c => c.CoordinadorId)
            .NotEmpty().WithMessage("El Coordinador de programa responsable es obligatorio.");

        RuleFor(c => c.Aportes)
            .Cascade(CascadeMode.Continue)
            .NotNull().WithMessage("Debe incluir al menos un aporte económico.")
            .Must(a => a != null && a.Count > 0).WithMessage("Debe incluir al menos un aporte económico.");

        RuleForEach(c => c.Aportes).ChildRules(aporte =>
        {
            aporte.RuleFor(a => a.DonanteId)
                .NotEmpty().WithMessage("El identificador del donante es obligatorio.");

            aporte.RuleFor(a => a.Monto)
                .GreaterThan(0m).WithMessage("El monto del aporte debe ser mayor que cero.");
        });

        RuleFor(c => c.Cobertura)
            .NotNull().WithMessage("La configuración de cobertura es obligatoria.")
            .DependentRules(() =>
            {
                When(c => c.Cobertura.Tipo == Domain.Programas.TipoCobertura.Parcial, () =>
                {
                    RuleFor(c => c.Cobertura.Porcentaje)
                        .NotNull().WithMessage("Para cobertura parcial se debe indicar el porcentaje.")
                        .InclusiveBetween(1, 99).WithMessage("El porcentaje de cobertura parcial debe estar entre 1 y 99.");
                });

                When(c => c.Cobertura.Tipo == Domain.Programas.TipoCobertura.MontoFijo, () =>
                {
                    RuleFor(c => c.Cobertura.MontoFijo)
                        .NotNull().WithMessage("Para cobertura de monto fijo se debe indicar el monto.")
                        .GreaterThan(0m).WithMessage("El monto fijo por periodo debe ser mayor que cero.");
                });
            });
    }
}

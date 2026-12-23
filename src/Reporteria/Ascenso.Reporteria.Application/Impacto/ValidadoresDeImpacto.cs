using Ascenso.Reporteria.Domain.Impacto;
using FluentValidation;

namespace Ascenso.Reporteria.Application.Impacto;

// Validación de forma del reporte de impacto (HU-68). Que el donante financie los programas elegidos lo decide el caso
// de uso con los datos del Área 3.

internal sealed class ValidadorDeGeneracionDeImpacto : AbstractValidator<GenerarReporteDeImpacto>
{
    public ValidadorDeGeneracionDeImpacto()
    {
        RuleFor(c => c.DonanteId).NotEmpty()
            .WithErrorCode(ImpactoErrors.DonanteRequerido.Codigo).WithMessage(ImpactoErrors.DonanteRequerido.Descripcion);
        RuleFor(c => c.Periodo).Must(p => !string.IsNullOrWhiteSpace(p))
            .WithErrorCode(ImpactoErrors.PeriodoRequerido.Codigo).WithMessage(ImpactoErrors.PeriodoRequerido.Descripcion);
    }
}

internal sealed class ValidadorDeProgramacionDeImpacto : AbstractValidator<ProgramarReporteDeImpacto>
{
    public ValidadorDeProgramacionDeImpacto() =>
        RuleFor(c => c.DonanteId).NotEmpty()
            .WithErrorCode(ImpactoErrors.DonanteRequerido.Codigo).WithMessage(ImpactoErrors.DonanteRequerido.Descripcion);
}

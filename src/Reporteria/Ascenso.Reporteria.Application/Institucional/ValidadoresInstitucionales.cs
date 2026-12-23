using Ascenso.Reporteria.Domain.Institucional;
using FluentValidation;

namespace Ascenso.Reporteria.Application.Institucional;

// Validación de forma del consolidado institucional (HU-69): agrupación conocida y formato csv o pdf al exportar.

internal static class ReglasInstitucionales
{
    public static bool AgrupacionConocida(ConsultaDelConsolidado? c) =>
        c is not null && (string.IsNullOrWhiteSpace(c.Agrupar)
                          || (Enum.TryParse<Agrupacion>(c.Agrupar, ignoreCase: true, out var agrupar) && Enum.IsDefined(agrupar)));

    public static IRuleBuilderOptions<T, ConsultaDelConsolidado> FiltrosValidos<T>(this IRuleBuilder<T, ConsultaDelConsolidado> regla) =>
        regla.Must(AgrupacionConocida)
            .WithErrorCode(InstitucionalErrors.FiltrosInvalidos.Codigo).WithMessage(InstitucionalErrors.FiltrosInvalidos.Descripcion);
}

internal sealed class ValidadorDelConsolidado : AbstractValidator<ConsultarConsolidadoInstitucional>
{
    public ValidadorDelConsolidado() => RuleFor(c => c.Consulta).FiltrosValidos();
}

internal sealed class ValidadorDeExportacionDelConsolidado : AbstractValidator<ExportarConsolidadoInstitucional>
{
    public ValidadorDeExportacionDelConsolidado()
    {
        RuleFor(c => c.Formato)
            .Must(f => Enum.TryParse<FormatoDeReporte>(f, ignoreCase: true, out var formato) && Enum.IsDefined(formato))
            .WithErrorCode(InstitucionalErrors.FormatoInvalido.Codigo).WithMessage(InstitucionalErrors.FormatoInvalido.Descripcion);
        RuleFor(c => c.Consulta).FiltrosValidos();
    }
}

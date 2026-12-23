using Ascenso.Reporteria.Domain.Indicadores;
using FluentValidation;

namespace Ascenso.Reporteria.Application.Indicadores;

// Validación de forma del panel de indicadores (HU-80): filtros opcionales pero nunca un id vacío, e indicador conocido.

internal static class ReglasDelPanel
{
    public static IRuleBuilderOptions<T, ConsultaDelPanel> FiltrosValidos<T>(this IRuleBuilder<T, ConsultaDelPanel> regla) => regla
        .Must(c => c is not null && c.ProgramaId != Guid.Empty && c.UniversidadId != Guid.Empty)
        .WithErrorCode(PanelErrors.FiltrosInvalidos.Codigo).WithMessage(PanelErrors.FiltrosInvalidos.Descripcion);

    public static bool IndicadorConocido(string? indicador) =>
        Enum.TryParse<IndicadorDelPanel>(indicador?.Replace("-", string.Empty), ignoreCase: true, out var valor) && Enum.IsDefined(valor);
}

internal sealed class ValidadorDelPanel : AbstractValidator<ConsultarPanelDeIndicadores>
{
    public ValidadorDelPanel() => RuleFor(c => c.Consulta).FiltrosValidos();
}

internal sealed class ValidadorDelDetalleDeIndicador : AbstractValidator<VerDetalleDeIndicador>
{
    public ValidadorDelDetalleDeIndicador()
    {
        RuleFor(c => c.Indicador).Must(ReglasDelPanel.IndicadorConocido)
            .WithErrorCode(PanelErrors.IndicadorInvalido.Codigo).WithMessage(PanelErrors.IndicadorInvalido.Descripcion);
        RuleFor(c => c.Consulta).FiltrosValidos();
    }
}

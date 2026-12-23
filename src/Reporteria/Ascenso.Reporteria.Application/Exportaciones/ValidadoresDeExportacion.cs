using Ascenso.Reporteria.Domain.Exportaciones;
using FluentValidation;

namespace Ascenso.Reporteria.Application.Exportaciones;

// Validación de forma de la exportación para auditoría externa (HU-72): o un periodo académico o un rango completo
// de fechas, nunca los dos ni ninguno. Que el rango no esté invertido ni sea demasiado largo lo decide FiltrosDeAuditoria.

internal static class ReglasDeAuditoria
{
    public static bool FiltrosBienFormados(SolicitudDeAuditoria? s)
    {
        if (s is null) return false;
        var conPeriodo = !string.IsNullOrWhiteSpace(s.Periodo);
        var conRango = s.Desde is not null || s.Hasta is not null;
        if (conPeriodo == conRango) return false;
        return conPeriodo || (s.Desde is not null && s.Hasta is not null);
    }

    public static IRuleBuilderOptions<T, SolicitudDeAuditoria> BienFormada<T>(this IRuleBuilder<T, SolicitudDeAuditoria> regla) => regla
        .Must(FiltrosBienFormados)
        .WithErrorCode(ExportacionErrors.FiltrosInvalidos.Codigo).WithMessage(ExportacionErrors.FiltrosInvalidos.Descripcion);
}

internal sealed class ValidadorDeEstimacionDeAuditoria : AbstractValidator<EstimarPaqueteDeAuditoria>
{
    public ValidadorDeEstimacionDeAuditoria() => RuleFor(c => c.Solicitud).BienFormada();
}

internal sealed class ValidadorDeSolicitudDeAuditoria : AbstractValidator<SolicitarExportacionParaAuditoria>
{
    public ValidadorDeSolicitudDeAuditoria() => RuleFor(c => c.Solicitud).BienFormada();
}

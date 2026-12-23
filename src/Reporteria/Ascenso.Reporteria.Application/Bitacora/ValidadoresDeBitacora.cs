using FluentValidation;

namespace Ascenso.Reporteria.Application.Bitacora;

// Validación de forma de la bitácora (HU-71) y de la línea de tiempo interna (HU-61) en el aspecto ValidacionBehavior.

internal static class ReglasDeBitacora
{
    public static IRuleBuilderOptions<T, FiltrosDeBitacora> RangoValido<T>(this IRuleBuilder<T, FiltrosDeBitacora> regla) => regla
        .Must(f => f is null || f.Desde is not { } desde || f.Hasta is not { } hasta || desde <= hasta)
        .WithErrorCode(ConsultaErrors.RangoInvalido.Codigo).WithMessage(ConsultaErrors.RangoInvalido.Descripcion);
}

internal sealed class ValidadorDeBusquedaEnBitacora : AbstractValidator<BuscarEnBitacora>
{
    public ValidadorDeBusquedaEnBitacora() => RuleFor(c => c.Filtros).RangoValido();
}

internal sealed class ValidadorDeExportacionDeBitacora : AbstractValidator<ExportarBitacora>
{
    public ValidadorDeExportacionDeBitacora()
    {
        RuleFor(c => c.Formato)
            .Must(f => f?.Trim().ToLowerInvariant() is "csv" or "pdf")
            .WithErrorCode(ConsultaErrors.FormatoInvalido.Codigo).WithMessage(ConsultaErrors.FormatoInvalido.Descripcion);
        RuleFor(c => c.Filtros).RangoValido();
    }
}

internal sealed class ValidadorDeLineaDeTiempo : AbstractValidator<ConsultarLineaDeTiempoDeBeca>
{
    public ValidadorDeLineaDeTiempo() =>
        RuleFor(c => c.BecaId).NotEmpty()
            .WithErrorCode(ConsultaDeLineaDeTiempoDeBecaHandler.BecaIdInvalido.Codigo)
            .WithMessage(ConsultaDeLineaDeTiempoDeBecaHandler.BecaIdInvalido.Descripcion);
}

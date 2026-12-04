using FluentValidation;

namespace Ascenso.Desembolsos.Application.DatosDePago;

public interface IDatosBancariosEntrada
{
    string Banco { get; }
    string TipoDeCuenta { get; }
    string NumeroDeCuenta { get; }
    TitularDto Titular { get; }
}

internal sealed class DatosBancariosEntradaValidator : AbstractValidator<IDatosBancariosEntrada>
{
    public DatosBancariosEntradaValidator()
    {
        RuleFor(x => x.Banco).NotEmpty().MaximumLength(100).WithName("banco");
        RuleFor(x => x.TipoDeCuenta).NotEmpty().WithName("tipo de cuenta");
        RuleFor(x => x.NumeroDeCuenta).NotEmpty().MaximumLength(40).WithName("número de cuenta");
        RuleFor(x => x.Titular).NotNull().WithName("titular");

        When(x => x.Titular is not null, () =>
        {
            RuleFor(x => x.Titular.Nombre).NotEmpty().MaximumLength(200).WithName("nombre del titular");
            RuleFor(x => x.Titular.Identificacion).NotEmpty().MaximumLength(30).WithName("identificación del titular");
        });
    }
}

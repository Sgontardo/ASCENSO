using Ascenso.Desembolsos.Application.Abstracciones;
using FluentValidation;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>
/// Paso 2 de HU-43: valida el código contra la huella de los datos, verifica la beca en Seguimiento y confirma el pago.
/// Corre dentro de TransaccionBehavior (desembolso Pagado + DesembolsoPagado en bitácora y outbox).
/// </summary>
public sealed record ConfirmarDesembolso(
    Guid DesembolsoId,
    DateOnly? FechaDePago,
    decimal? Monto,
    string? Moneda,
    string? Metodo,
    string? Referencia,
    string? DestinatarioTipo,
    Guid? DestinatarioId,
    bool ConfirmaPagoParcial,
    string Codigo) : IComando<ConfirmacionDeDesembolsoDto>, IDatosDelPagoEntrada
{
    public override string ToString() => nameof(ConfirmarDesembolso);
}

public sealed class ConfirmarDesembolsoValidator : AbstractValidator<ConfirmarDesembolso>
{
    public ConfirmarDesembolsoValidator()
    {
        Include(new DatosDelPagoEntradaValidator());
        RuleFor(x => x.Codigo).NotEmpty().WithName("código de verificación");
    }
}
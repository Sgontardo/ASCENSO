namespace Ascenso.Desembolsos.Domain.Calendario;

/// <summary>Resultado de confirmar un pago: el desembolso Pagado y, si el pago fue parcial, el Programado por la diferencia.</summary>
public sealed record ResultadoDeConfirmacion(Desembolso Pagado, Desembolso? Diferencia);
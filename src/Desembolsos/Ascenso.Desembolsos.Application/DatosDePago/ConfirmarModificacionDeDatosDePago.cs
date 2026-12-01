using Ascenso.Desembolsos.Application.Abstracciones;

namespace Ascenso.Desembolsos.Application.DatosDePago;

/// <summary>
/// Paso 2 de HU-41: valida el código OTP contra la huella de los datos y confirma la modificación.
/// Corre dentro de TransaccionBehavior (datos + historial + DatosDePagoModificados en bitácora y outbox).
/// </summary>
public sealed record ConfirmarModificacionDeDatosDePago(
    bool ComoFinanzas,
    Guid? BecarioIdObjetivo,
    string Banco,
    string TipoDeCuenta,
    string NumeroDeCuenta,
    TitularDto Titular,
    bool ConfirmaTitularTercero,
    string Codigo) : IComando<DatosDePagoDto>, IDatosBancariosEntrada
{
    public override string ToString() => nameof(ConfirmarModificacionDeDatosDePago);
}

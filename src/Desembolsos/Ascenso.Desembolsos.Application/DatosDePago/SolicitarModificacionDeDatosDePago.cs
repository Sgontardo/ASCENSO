using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Comun;
using MediatR;

namespace Ascenso.Desembolsos.Application.DatosDePago;

/// <summary>
/// Paso 1 de HU-41: valida los datos nuevos y emite el código de un solo uso ligado a ellos.
/// No implementa IComandoBase porque no abre transacción de negocio (solo escribe en bitácora si emite).
/// </summary>
public sealed record SolicitarModificacionDeDatosDePago(
    bool ComoFinanzas,
    Guid? BecarioIdObjetivo,
    string Banco,
    string TipoDeCuenta,
    string NumeroDeCuenta,
    TitularDto Titular,
    bool ConfirmaTitularTercero) : IRequest<Result<EmisionDeOtp>>, IDatosBancariosEntrada
{
    public override string ToString() => nameof(SolicitarModificacionDeDatosDePago);
}

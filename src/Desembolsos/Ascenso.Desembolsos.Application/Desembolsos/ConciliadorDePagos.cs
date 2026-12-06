using Ascenso.Desembolsos.Application.Abstracciones;
using Ascenso.Desembolsos.Domain.Calendario;
using Ascenso.Desembolsos.Domain.Comun;

namespace Ascenso.Desembolsos.Application.Desembolsos;

/// <summary>
/// HU-43 decisión 4: cuando la beca pasa a Suspendida, Revocada o Concluida, marca los pagos confirmados después
/// de ese instante para que el Administrador financiero los concilie. No revierte nada: la transferencia ya ocurrió.
/// Idempotente por desembolso, porque los eventos de cambio de estado pueden llegar repetidos.
/// </summary>
public sealed class ConciliadorDePagos : IConciliadorDePagos
{
    private readonly IConciliacionDePagosRepository _repositorio;
    private readonly IReloj _reloj;

    public ConciliadorDePagos(IConciliacionDePagosRepository repositorio, IReloj reloj)
    {
        _repositorio = repositorio;
        _reloj = reloj;
    }

    public async Task<Result<int>> ConciliarAsync(
        BecaId becaId, EstadoDeBecaParaCalendario nuevoEstado, DateTimeOffset instanteDelCambio, CancellationToken ct)
    {
        if (!ConciliacionDePago.EstadoConcilia(nuevoEstado))
            return Result.Exito(0);

        var pagos = await _repositorio.ObtenerPagosConfirmadosAsync(becaId, ct);
        var registradas = 0;

        foreach (var pago in pagos.Where(p => ConciliacionDePago.EsPosterior(p.ConfirmadoEn, instanteDelCambio)))
        {
            if (await _repositorio.ExisteParaDesembolsoAsync(pago.DesembolsoId, ct))
                continue;

            var conciliacion = ConciliacionDePago.Detectar(
                becaId, pago.BecarioId, pago.DesembolsoId, pago.Monto, nuevoEstado,
                instanteDelCambio, pago.ConfirmadoEn, _reloj.Ahora);

            await _repositorio.AgregarAsync(conciliacion, ct);
            registradas++;
        }

        return Result.Exito(registradas);
    }
}
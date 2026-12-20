using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Consultas;
using Ascenso.GestionDeBecas.Domain.CicloDeVida.Becas;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Renovaciones;

public sealed record ContextoDeRenovacion(
    VentanaDeRenovacion Ventana, Dinero? Monto, decimal PromedioMinimo, EvaluacionAcademicaVigente? Evaluacion,
    Guid CoordinadorId, bool ConflictoDeInteres);

public interface IContextosDeRenovacion
{
    Task<ContextoDeRenovacion?> ObtenerAsync(Beca beca, CancellationToken ct);
}

public sealed record SolicitarRenovacion(Guid BecaId, Guid Titular) : IRequest<Result<RenovacionDto>>;
public sealed record AprobarRenovacion(Guid BecaId, Guid RenovacionId, Guid Coordinador) : IRequest<Result<RenovacionDto>>;

public sealed class OperacionesDeRenovacion(IBecaRepository becas, IContextosDeRenovacion contextos,
    GestionarReservaDeRenovacion reservas, IUnidadDeTrabajo unidad, IReloj reloj)
    : IRequestHandler<SolicitarRenovacion, Result<RenovacionDto>>,
      IRequestHandler<AprobarRenovacion, Result<RenovacionDto>>
{
    public async Task<Result<RenovacionDto>> Handle(SolicitarRenovacion solicitud, CancellationToken ct)
    {
        if (solicitud.BecaId == Guid.Empty || solicitud.Titular == Guid.Empty)
            return Error.Validacion("La beca y el titular son obligatorios.");

        Guid renovacionId;
        await unidad.IniciarTransaccionAsync(ct);
        try
        {
            var beca = await becas.ObtenerPorIdConBloqueoAsync(new BecaId(solicitud.BecaId), ct);
            if (beca is null || beca.PersonaId.Valor != solicitud.Titular)
                return Error.NoEncontrado("No existe la beca para el titular autenticado.");

            var contexto = await contextos.ObtenerAsync(beca, ct);
            if (contexto is null)
                return Error.Conflicto(ElegibilidadDeRenovacion.Motivo(beca.Estado,
                    beca.DuracionEnPeriodos - beca.PeriodosCubiertos, null, reloj.Ahora)!);

            var existente = beca.BuscarRenovacionDelPeriodo(contexto.Ventana.PeriodoAcademicoId);
            if (existente is not null)
                return Desde(existente) with { Duplicada = true };
            else
            {
                renovacionId = Guid.NewGuid();
                var decision = ContextoDeDecision.Crear(solicitud.Titular, "Becario", reloj.Ahora, "Solicitar renovación").Valor;
                var creada = beca.SolicitarRenovacion(renovacionId, contexto.Ventana, contexto.Monto, decision, contexto.CoordinadorId);
                if (creada.EsFallo)
                    return creada.Error;
                await becas.GuardarAsync(beca, ct);
                await unidad.ConfirmarAsync(ct);
            }
        }
        finally
        {
            await unidad.RevertirAsync(CancellationToken.None);
        }

        await reservas.EjecutarAsync(renovacionId, ct);
        var actual = await becas.ObtenerPorIdAsync(new BecaId(solicitud.BecaId), ct);
        return Desde(actual!.BuscarRenovacion(renovacionId)!);
    }

    public Task<Result<RenovacionDto>> Handle(AprobarRenovacion solicitud, CancellationToken ct)
    {
        if (solicitud.BecaId == Guid.Empty || solicitud.RenovacionId == Guid.Empty || solicitud.Coordinador == Guid.Empty)
            return Task.FromResult(Result.Fallo<RenovacionDto>(Error.Validacion("Faltan datos de la aprobación.")));

        return ConfirmarReservaYDecidirAsync(solicitud.BecaId, solicitud.RenovacionId, solicitud.Coordinador, recuperar: true, ct);
    }

    private async Task<Result<RenovacionDto>> ConfirmarReservaYDecidirAsync(
        Guid becaId, Guid renovacionId, Guid actorId, bool recuperar, CancellationToken ct)
    {
        await unidad.IniciarTransaccionAsync(ct);
        try
        {
            var beca = await becas.ObtenerPorIdConBloqueoAsync(new BecaId(becaId), ct);
            var renovacion = beca?.BuscarRenovacion(renovacionId);
            if (beca is null || renovacion is null)
                return Error.NoEncontrado("No existe la solicitud de renovación.");

            var contexto = await contextos.ObtenerAsync(beca, ct);
            if (contexto is null || contexto.CoordinadorId != actorId || contexto.ConflictoDeInteres)
                return Error.AccesoDenegado;

            if (renovacion.Estado == EstadoDeRenovacion.Aprobada)
                return Desde(renovacion);

            if (renovacion.Estado != EstadoDeRenovacion.PendienteDeEvaluacion || renovacion.Periodo <= beca.PeriodoActual
                || beca.Estado is not (EstadoBeca.Activa or EstadoBeca.Renovada)
                || contexto.Ventana.PeriodoAcademicoId != renovacion.PeriodoAcademicoId)
                return Error.Conflicto("La beca o la solicitud ya no admiten esta operación.");

            var dictamen = DictamenDeRenovacion.Evaluar(beca, renovacion, contexto.Evaluacion,
                contexto.PromedioMinimo);
            if (dictamen.Motivo is not (MotivoDeDictamen.Aprobable or MotivoDeDictamen.ReservaPendiente))
                return Error.Conflicto($"La renovación no es aprobable ({dictamen.Motivo}).");

            if (renovacion.ReservaId is null)
            {
                if (!recuperar || renovacion.Resultado != ResultadoDeReserva.ReservaSolicitada)
                    return Error.Conflicto("Programas aún no confirmó la reserva para la renovación.");
                await unidad.RevertirAsync(ct);
                await reservas.EjecutarAsync(renovacionId, ct);
                return await ConfirmarReservaYDecidirAsync(becaId, renovacionId, actorId, false, ct);
            }

            var decision = ContextoDeDecision.Crear(actorId, "Coordinador", reloj.Ahora, "Aprobar renovación").Valor;
            var resultado = beca.AprobarRenovacion(renovacion, dictamen, decision);
            if (resultado.EsFallo)
                return resultado.Error;

            await becas.GuardarAsync(beca, ct);
            await unidad.ConfirmarAsync(ct);
            return Desde(renovacion);
        }
        finally
        {
            await unidad.RevertirAsync(CancellationToken.None);
        }
    }

    private static RenovacionDto Desde(Renovacion r) =>
        new(r.Id, r.PeriodoAcademicoId, r.Periodo.Codigo, r.Monto?.Monto, r.Monto?.Moneda, r.Estado.ToString(), r.Resultado.ToString());
}

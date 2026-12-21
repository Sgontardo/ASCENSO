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
    Task<ContextoDeRenovacion?> ObtenerAsync(Beca beca, CancellationToken ct, bool bloquear = true);
}

public sealed record SolicitarRenovacion(Guid BecaId, Guid Titular) : IRequest<Result<RenovacionDto>>;
public sealed record AprobarRenovacion(Guid BecaId, Guid RenovacionId, Guid Coordinador) : IRequest<Result<RenovacionDto>>;

public record RechazarRenovacion(Guid BecaId, Guid RenovacionId, Guid Coordinador, string? Motivo) : IRequest<Result<RenovacionDto>>;

public sealed class OperacionesDeRenovacion(IBecaRepository becas, IContextosDeRenovacion contextos,
    GestionarReservaDeRenovacion reservas, IAccesoRenovaciones acceso, ILecturaRenovaciones lectura,
    Seguimiento.IConfiguracionDelPrograma programas, ILiberarRenovacion liberar, IUnidadDeTrabajo unidad, IReloj reloj)
    : IRequestHandler<SolicitarRenovacion, Result<RenovacionDto>>,
      IRequestHandler<RechazarRenovacion, Result<RenovacionDto>>,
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

            if (beca.Estado == EstadoBeca.Concluida)
                return Error.Conflicto("La beca está Concluida. Debe postular de nuevo.");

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

    public Task<Result<RenovacionDto>> Handle(AprobarRenovacion cmd, CancellationToken ct) =>
        Decidir(cmd, null, ct);

    public Task<Result<RenovacionDto>> Handle(RechazarRenovacion cmd, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(cmd.Motivo)
            ? Task.FromResult(Result.Fallo<RenovacionDto>(Error.Validacion("El motivo es obligatorio.")))
            : Decidir(new(cmd.BecaId,cmd.RenovacionId,cmd.Coordinador), cmd.Motivo.Trim(), ct);

    private async Task<Result<RenovacionDto>> Decidir(AprobarRenovacion cmd, string? rechazo, CancellationToken ct)
    {
        var id = new BecaId(cmd.BecaId);
        var actor = cmd.Coordinador;
        if (actor == Guid.Empty || cmd.RenovacionId == Guid.Empty || cmd.BecaId == Guid.Empty)
            return Error.Validacion("Faltan datos de la decisión.");
        var previa = await becas.ObtenerPorIdAsync(id,ct);
        if (previa?.BuscarRenovacion(cmd.RenovacionId) == null) return Error.NoEncontrado("Solicitud inexistente.");
        var permiso = await acceso.VerificarAsync(actor,previa.ProgramaId.Valor,previa.PersonaId.Valor,ct);
        if (permiso.EsFallo) return permiso.Error;
        var conflicto = await acceso.Conflicto(actor,previa.PersonaId.Valor,ct);
        if (conflicto.EsFallo) return conflicto.Error;
        if (conflicto.Valor) return Error.AccesoDenegado;
        var config = await programas.Obtener(previa.ProgramaId.Valor,previa.UniversidadId.Valor,ct);
        RespuestaDeReserva? respuesta = null;
        for (var paso = 0; paso < 2; paso++)
        {
            await unidad.IniciarTransaccionAsync(ct);
            try
            {
                var b = await becas.ObtenerPorIdConBloqueoAsync(id,ct);
                var r = b?.BuscarRenovacion(cmd.RenovacionId);
                if (b == null || r == null || b.VersionDeEstado != previa.VersionDeEstado ||
                    b.PersonaId != previa.PersonaId || b.ProgramaId != previa.ProgramaId ||
                    b.UniversidadId != previa.UniversidadId || r.Estado != EstadoDeRenovacion.PendienteDeEvaluacion ||
                    r.Periodo <= b.PeriodoActual || b.Estado is not (EstadoBeca.Activa or EstadoBeca.Renovada))
                    return Error.Conflicto("La beca o solicitud cambió.");
                if (rechazo == null && r.LiberacionPendiente)
                    return Error.Conflicto("Hay una liberación presupuestaria en curso.");
                var contexto = await contextos.ObtenerAsync(b,ct);
                if (contexto != null && (contexto.CoordinadorId != actor || contexto.ConflictoDeInteres))
                    return Error.AccesoDenegado;
                if (contexto != null && contexto.Ventana.PeriodoAcademicoId != r.PeriodoAcademicoId)
                    return Error.Conflicto("Periodo solicitado incompatible.");
                var minimo = (config.EsExito ? config.Valor.PromedioMinimoDeRenovacion : null) ?? contexto?.PromedioMinimo;
                if (minimo == null) return new Error("Seguimiento.Dependencia","Falta el mínimo de renovación.");
                var evaluacion = await lectura.Evaluar(b,contexto,ct);
                var d = DictamenDeRenovacion.Evaluar(b,r,evaluacion,minimo.Value);
                if (d.Motivo == MotivoDeDictamen.EvaluacionNoDisponible)
                    return Error.Conflicto("En espera del reporte académico.");
                if (rechazo == null && d.Motivo == MotivoDeDictamen.ReservaPendiente)
                {
                    if (r.Monto == null) return Error.Conflicto("Monto pendiente de calcular.");
                    if (paso == 1)
                        return Desde(r) with { Disponible = respuesta?.Disponible, EnCurso = r.Resultado == ResultadoDeReserva.ReservaSolicitada };
                    await lectura.Reintentar(r.Id,reloj.Ahora,ct);
                    await unidad.ConfirmarAsync(ct);
                }
                else
                {
                    if (rechazo == null && d.Motivo != MotivoDeDictamen.Aprobable)
                        return Error.Conflicto(d.Motivo == MotivoDeDictamen.ConsecuenciaPendiente
                            ? "Primero debe decidirse la consecuencia pendiente." : $"Renovación no aprobable ({d.Motivo}).");
                    var decision = ContextoDeDecision.Crear(actor,"Coordinador",reloj.Ahora,rechazo ?? "Aprobar renovación");
                    if (decision.EsFallo) return decision.Error;
                    var cambio = rechazo == null ? b.AprobarRenovacion(r,d,decision.Valor) : b.RechazarRenovacion(r,rechazo,decision.Valor,d);
                    if (cambio.EsFallo) return cambio.Error;
                    await becas.GuardarAsync(b,ct);
                    await unidad.ConfirmarAsync(ct);
                    if (rechazo != null) await liberar.IntentarAsync(r.Id,ct);
                    return Desde(r);
                }
            }
            finally { await unidad.RevertirAsync(CancellationToken.None); }
            respuesta = await reservas.EjecutarAsync(cmd.RenovacionId,ct);
        }
        return Error.Conflicto("Reserva pendiente.");
    }

    private static RenovacionDto Desde(Renovacion r) =>
        new(r.Id, r.PeriodoAcademicoId, r.Periodo.Codigo, r.Monto?.Monto, r.Monto?.Moneda, r.Estado.ToString(), r.Resultado.ToString());
}

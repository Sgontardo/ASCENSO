using Ascenso.GestionDeBecas.Application.Abstracciones;
using Ascenso.GestionDeBecas.Application.Renovaciones;
using Ascenso.GestionDeBecas.Application.Seguimiento;
using Ascenso.GestionDeBecas.Domain.Comun;
using MediatR;

namespace Ascenso.GestionDeBecas.Application.Conclusion;

public sealed record AutorizarSolicitudTardia(Guid BecaId, Guid Actor, DateTimeOffset Plazo, string Justificacion)
    : IRequest<Result>;

public sealed class AutorizarSolicitudTardiaHandler(IBecaRepository repo, IUnidadDeTrabajo unidad, IReloj reloj,
    IContextosDeRenovacion contextos, IConfiguracionDelPrograma programas) : IRequestHandler<AutorizarSolicitudTardia, Result>
{
    public async Task<Result> Handle(AutorizarSolicitudTardia solicitud, CancellationToken ct)
    {
        if (solicitud.BecaId == Guid.Empty || solicitud.Plazo <= reloj.Ahora || string.IsNullOrWhiteSpace(solicitud.Justificacion))
            return Error.Validacion("Indique beca, plazo futuro y justificación.");
        var previa = await repo.ObtenerPorIdAsync(new BecaId(solicitud.BecaId), ct);
        if (previa == null) return Error.NoEncontrado("Beca inexistente.");
        var cfg = await programas.Obtener(previa.ProgramaId.Valor, previa.UniversidadId.Valor, ct);
        if (cfg.EsFallo || cfg.Valor.ExcepcionAConclusionAutomatica == null)
            return new Error("Seguimiento.Dependencia", "Configuración de excepción indisponible.");
        if (cfg.Valor.CoordinadorId != solicitud.Actor) return Error.AccesoDenegado;
        if (cfg.Valor.ExcepcionAConclusionAutomatica != true) return Error.Conflicto("El programa no admite excepciones.");
        await unidad.IniciarTransaccionAsync(ct);
        try
        {
            var b = await repo.ObtenerPorIdConBloqueoAsync(previa.Id, ct);
            if (b == null || b.PeriodoAcademicoId != previa.PeriodoAcademicoId || !b.SinSolicitud)
                return Error.Conflicto("La beca no está marcada sin solicitud.");
            var contexto = await contextos.ObtenerAsync(b, ct);
            if (contexto?.CoordinadorId != solicitud.Actor || contexto.ConflictoDeInteres ||
                contexto.Ventana.PeriodoAcademicoId != b.Cierre?.Siguiente)
                return Error.AccesoDenegado;
            var decision = ContextoDeDecision.Crear(solicitud.Actor, "Coordinador", reloj.Ahora, solicitud.Justificacion);
            if (decision.EsFallo) return decision.Error;
            var resultado = b.AutorizarSolicitudTardia(solicitud.Plazo, decision.Valor);
            if (resultado.EsFallo) return resultado;
            await repo.GuardarAsync(b, ct);
            await unidad.ConfirmarAsync(ct);
            return Result.Exito();
        }
        finally { await unidad.RevertirAsync(CancellationToken.None); }
    }
}
